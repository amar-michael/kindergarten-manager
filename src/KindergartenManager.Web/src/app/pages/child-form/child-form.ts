import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, OnInit, computed, effect, inject, input, numberAttribute, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { catchError, combineLatest, map, of, shareReplay, startWith, switchMap } from 'rxjs';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ChildDetails, CreateChildRequest, DiscountType, UpdateChildRequest, ValidationProblem } from '../../core/api.models';
import { ApiService } from '../../core/api.service';
import { ThemeService } from '../../core/theme.service';
import { tierLabel } from '../../shared/late-pickup';
import { startYearOf } from '../../shared/school-year';

/** Israeli ID check digit, the same rule as NationalId.IsValid in C#. Empty is allowed. */
export function isValidNationalId(value: string | null | undefined): boolean {
  if (!value || !value.trim()) {
    return true;
  }
  const id = value.trim();
  if (!/^\d{1,9}$/.test(id)) {
    return false;
  }
  const digits = id.padStart(9, '0');
  let sum = 0;
  for (let i = 0; i < 9; i++) {
    const product = Number(digits[i]) * (i % 2 === 0 ? 1 : 2);
    sum += product > 9 ? product - 9 : product;
  }
  return sum % 10 === 0;
}

/**
 * Adds a child (/children/new?kindergartenId=1) or edits one (/children/5/edit).
 * The browser checks the obvious mistakes for a quick answer; the server checks
 * everything again, and its error messages are shown next to the fields.
 */
@Component({
  selector: 'app-child-form',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './child-form.html',
})
export class ChildForm implements OnInit {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly fb = inject(FormBuilder);

  /** From the route, when editing: /children/:id/edit */
  readonly id = input(undefined, { transform: (v: unknown) => (v == null ? undefined : numberAttribute(v)) });
  /** From the query string, when adding: ?kindergartenId=1 */
  readonly kindergartenId = input(undefined, { transform: (v: unknown) => (v == null ? undefined : numberAttribute(v)) });

  protected readonly isEdit = computed(() => this.id() !== undefined);
  protected readonly saving = signal(false);
  protected readonly loaded = signal<ChildDetails | null>(null);
  /** Errors from the server, by field name (camelCase), plus '' for general errors. */
  protected readonly serverErrors = signal<Record<string, string[]>>({});

  protected readonly families = toSignal(this.api.getFamilies(), { initialValue: [] });

  protected readonly form = this.fb.nonNullable.group({
    kindergartenId: [0, Validators.min(1)],
    familyId: [0, Validators.min(1)],
    firstName: ['', [Validators.required, Validators.maxLength(50)]],
    lastName: ['', [Validators.required, Validators.maxLength(50)]],
    nationalId: [''],
    birthDate: [''],
    startDate: ['', Validators.required],
    endDate: [''],
    noRefundExempt: [false],
    adaptationHours: [0, [Validators.min(0), Validators.max(200)]],
    deposit: [500, [Validators.min(0)]],
    depositPaid: [false],
    basePrice: [null as number | null, [Validators.min(0)]],
    discountType: ['None' as DiscountType],
    discountValue: [0, [Validators.min(0)]],
    notes: ['', Validators.maxLength(500)],
    latePickupOptionId: [null as number | null],
  });

  protected readonly tierLabel = tierLabel;

  private readonly allKindergartens = toSignal(this.api.getKindergartens(), { initialValue: [] });
  private readonly allYears = toSignal(this.api.getSchoolYears(), { initialValue: [] });
  private readonly startDateValue = toSignal(
    this.form.controls.startDate.valueChanges.pipe(startWith(this.form.controls.startDate.value)),
    { initialValue: '' },
  );

  /**
   * The kindergartens active in the school year of the start date (this year if
   * no date yet). When editing, the child's own kindergarten is always there.
   */
  protected readonly kindergartens = computed(() => {
    const year = this.allYears().find((y) => y.startYear === startYearOf(this.startDateValue() || new Date()));
    const own = this.loaded()?.kindergartenId;
    return this.allKindergartens().filter((k) => k.id === own || (year !== undefined && k.schoolYearIds.includes(year.id)));
  });

  private readonly schoolYears$ = this.api.getSchoolYears().pipe(shareReplay(1));

  /** The chosen kindergarten and start date: the tiers and prices depend on both (the date gives the school year). */
  private readonly context$ = combineLatest([
    this.form.controls.kindergartenId.valueChanges.pipe(startWith(this.form.controls.kindergartenId.value)),
    this.form.controls.startDate.valueChanges.pipe(startWith(this.form.controls.startDate.value)),
  ]).pipe(shareReplay({ bufferSize: 1, refCount: true }));

  /** The late pickup tiers of the chosen kindergarten, in the school year of the start date. */
  protected readonly tiers = toSignal(
    this.context$.pipe(
      switchMap(([id, startDate]) =>
        id > 0
          ? this.api.getKindergartenLatePickupOptions(id, startDate || undefined).pipe(
              map((t) => t.options),
              catchError(() => of([])),   // the school year is not open: the server says so on saving
            )
          : of([]),
      ),
    ),
    { initialValue: [] },
  );

  /** The chosen kindergarten, as a signal. */
  private readonly chosenKindergartenId = toSignal(
    this.form.controls.kindergartenId.valueChanges.pipe(startWith(this.form.controls.kindergartenId.value)),
    { initialValue: 0 },
  );

  constructor() {
    // The page takes the shades of the chosen kindergarten's color.
    const theme = inject(ThemeService);
    effect(() => {
      const id = this.chosenKindergartenId();
      theme.useKindergartenColor(this.kindergartens().find((k) => k.id === id)?.themeColor);
    });
    inject(DestroyRef).onDestroy(() => theme.reset());

    // A tier of another kindergarten or year is cleared.
    effect(() => {
      const chosen = this.form.controls.latePickupOptionId.value;
      if (chosen !== null && !this.tiers().some((t) => t.id === chosen)) {
        this.form.controls.latePickupOptionId.setValue(null);
      }
    });

    // When adding, the deposit starts from the kindergarten's setting for the school year, unless it was typed.
    combineLatest([this.context$, this.schoolYears$])
      .pipe(
        switchMap(([[id, startDate], years]) => {
          const year = years.find((y) => y.startYear === startYearOf(startDate || new Date()));
          return id > 0 && year && !this.isEdit() ? this.api.getSettings(year.id, id).pipe(catchError(() => of([]))) : of([]);
        }),
        takeUntilDestroyed(),
      )
      .subscribe((settings) => {
        const deposit = settings.find((s) => s.key === 'Billing.Deposit')?.effectiveValue;
        if (deposit != null && !this.form.controls.deposit.dirty) {
          this.form.controls.deposit.setValue(deposit);
        }
      });
  }

  ngOnInit(): void {
    const id = this.id();
    if (id === undefined) {
      this.form.patchValue({ kindergartenId: this.kindergartenId() ?? 0 });
      return;
    }

    this.api.getChild(id).subscribe({
      next: (child) => {
        this.loaded.set(child);
        this.form.patchValue({
          kindergartenId: child.kindergartenId,
          familyId: child.familyId,
          firstName: child.firstName,
          lastName: child.lastName,
          birthDate: child.birthDate ?? '',
          startDate: child.startDate,
          endDate: child.endDate ?? '',
          noRefundExempt: child.noRefund?.exempt ?? false,
          notes: child.notes ?? '',
        });
        // Only these can be changed after the child is created. The ID number is
        // never sent back to the browser in full, so it is entered again only to change it.
        for (const name of ['kindergartenId', 'familyId', 'startDate', 'adaptationHours', 'deposit',
                            'basePrice', 'discountType', 'discountValue'] as const) {
          this.form.controls[name].disable();
        }
      },
      error: () => this.serverErrors.set({ '': ['הילד לא נמצא.'] }),
    });
  }

  /**
   * The end date is in June, July or August: by the contract the family pays until
   * the end of the year (the month is a setting; June by default), unless exempted.
   */
  protected leavesLateInYear(): boolean {
    const end = this.form.controls.endDate.value;
    const month = end ? Number(end.slice(5, 7)) : 0;
    return month >= 6 && month <= 8;
  }

  protected invalid(name: keyof typeof this.form.controls): boolean {
    const control = this.form.controls[name];
    return (control.invalid && control.touched) || !!this.serverErrors()[name]?.length;
  }

  protected nationalIdInvalid(): boolean {
    const control = this.form.controls.nationalId;
    return control.touched && !isValidNationalId(control.value);
  }

  protected save(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.nationalIdInvalid()) {
      return;
    }

    const v = this.form.getRawValue();
    const blank = (s: string) => (s.trim() ? s.trim() : null);
    this.saving.set(true);
    this.serverErrors.set({});

    const id = this.id();
    const request$ =
      id === undefined
        ? this.api.createChild({
            kindergartenId: v.kindergartenId,
            familyId: v.familyId,
            firstName: v.firstName,
            lastName: v.lastName,
            nationalId: blank(v.nationalId),
            birthDate: blank(v.birthDate),
            startDate: v.startDate,
            adaptationHours: v.adaptationHours,
            deposit: v.deposit,
            depositPaid: v.depositPaid,
            depositPaidDate: null,
            basePrice: v.basePrice,
            discountType: v.discountType,
            discountValue: v.discountValue,
            notes: blank(v.notes),
            latePickupOptionId: v.latePickupOptionId,
          } satisfies CreateChildRequest)
        : this.api.updateChild(id, {
            firstName: v.firstName,
            lastName: v.lastName,
            // Empty = keep the stored number: the browser never received it in full.
            nationalId: blank(v.nationalId),
            birthDate: blank(v.birthDate),
            endDate: blank(v.endDate),
            notes: blank(v.notes),
            noRefundExempt: this.leavesLateInYear() ? v.noRefundExempt : null,
          } satisfies UpdateChildRequest);

    request$.subscribe({
      next: (child) => this.router.navigate(['/children', child.id]),
      error: (error: HttpErrorResponse) => {
        this.saving.set(false);
        this.serverErrors.set(toFieldErrors(error));
      },
    });
  }
}

/** ASP.NET Core sends { errors: { FirstName: [...] } }; the form uses camelCase names. */
function toFieldErrors(error: HttpErrorResponse): Record<string, string[]> {
  const problem = error.error as ValidationProblem | null;
  if (error.status === 400 && problem?.errors) {
    return Object.fromEntries(
      Object.entries(problem.errors).map(([key, messages]) => [key.charAt(0).toLowerCase() + key.slice(1), messages]),
    );
  }
  return { '': [problem?.detail ?? 'השמירה נכשלה. נסו שוב.'] };
}
