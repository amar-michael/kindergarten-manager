import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, effect, inject, input, numberAttribute, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, combineLatest, debounceTime, of, switchMap } from 'rxjs';
import { ChargePreview, ChildDetails, REGISTRATION_STATUS_TEXT } from '../../core/api.models';
import { ApiService } from '../../core/api.service';
import { ThemeService } from '../../core/theme.service';
import { errorMessage, hhmm, tierLabel } from '../../shared/late-pickup';

/** "yyyy-MM-dd" of today, for the date picker. */
function today(): string {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
}

/** "yyyy-MM" of the current month, for the month picker. */
function currentMonth(): string {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}`;
}

@Component({
  selector: 'app-child-details',
  imports: [RouterLink, DatePipe, CurrencyPipe, DecimalPipe],
  templateUrl: './child-details.html',
})
export class ChildDetailsPage {
  private readonly api = inject(ApiService);

  /** From the route: /children/:id */
  readonly id = input.required({ transform: numberAttribute });

  protected readonly notFound = signal(false);
  protected readonly month = signal(currentMonth());
  protected readonly campDays = signal(0);

  protected readonly hhmm = hhmm;
  protected readonly tierLabel = tierLabel;

  /** The tier chosen for starting late pickup. */
  protected readonly selectedTier = signal<number | null>(null);

  /** The late pickup form. */
  protected readonly lateDate = signal(today());
  protected readonly lateTime = signal('');
  protected readonly lateNotes = signal('');
  protected readonly lateError = signal<string | null>(null);
  protected readonly lateSaving = signal(false);

  /** Month chosen for starting or stopping late pickup. */
  protected readonly extendedDayMonth = signal(currentMonth());
  protected readonly extendedDayError = signal<string | null>(null);
  protected readonly extendedDaySaving = signal(false);
  /** Changed after a save, so the child and the charge preview are loaded again. */
  private readonly version = signal(0);

  protected readonly child = toSignal<ChildDetails | null>(
    combineLatest([toObservable(this.id), toObservable(this.version)]).pipe(
      switchMap(([id]) =>
        this.api.getChild(id).pipe(
          catchError(() => {
            this.notFound.set(true);
            return of(null);
          }),
        ),
      ),
    ),
  );

  constructor() {
    // The page takes the shades of the child's kindergarten color.
    const theme = inject(ThemeService);
    effect(() => theme.useKindergartenColor(this.child()?.kindergartenColor));
    inject(DestroyRef).onDestroy(() => theme.reset());
  }

  /**
   * The tiers offered in the child's kindergarten, in the school year of the chosen month.
   * null when that year was not opened yet.
   */
  protected readonly tiers = toSignal(
    combineLatest([toObservable(this.child), toObservable(this.extendedDayMonth)]).pipe(
      switchMap(([c, month]) =>
        c && month
          ? this.api.getKindergartenLatePickupOptions(c.kindergartenId, `${month}-01`).pipe(catchError(() => of(null)))
          : of(null),
      ),
    ),
  );

  /** Recalculated by the server's billing rules whenever the month or camp days change. */
  protected readonly preview = toSignal<ChargePreview | null>(
    combineLatest([toObservable(this.id), toObservable(this.month), toObservable(this.campDays), toObservable(this.version)]).pipe(
      debounceTime(250),
      switchMap(([id, month, campDays]) =>
        month ? this.api.getChargePreview(id, month, campDays).pipe(catchError(() => of(null))) : of(null),
      ),
    ),
  );

  protected readonly statusText = REGISTRATION_STATUS_TEXT;

  protected readonly discountLabels: Record<string, string> = {
    None: 'ללא',
    Fixed: 'סכום קבוע',
    Percent: 'אחוזים',
  };

  /** True if the child has late pickup in the chosen month: then it can be stopped after it. */
  protected hasOpenExtendedDay(child: ChildDetails): boolean {
    const month = `${this.extendedDayMonth()}-01`;
    return child.extendedDays.some((p) => p.fromMonth <= month && p.toMonth >= month);
  }

  /** The chosen tier, if it is offered in the chosen month's year; otherwise the first one. */
  protected chosenTier(): number | undefined {
    const options = this.tiers()?.options ?? [];
    const selected = this.selectedTier();
    return options.some((o) => o.id === selected) ? selected! : options[0]?.id;
  }

  protected startExtendedDay(): void {
    const tier = this.chosenTier();
    if (tier == null) {
      this.extendedDayError.set('אין מדרגות יציאה מאוחרת בגן. אפשר להגדיר אותן בדף ההגדרות.');
      return;
    }
    this.saveExtendedDay(this.api.startExtendedDay(this.id(), this.extendedDayMonth(), tier));
  }

  protected stopExtendedDay(): void {
    this.saveExtendedDay(this.api.stopExtendedDay(this.id(), this.extendedDayMonth()));
  }

  private saveExtendedDay(request$: ReturnType<ApiService['startExtendedDay']>): void {
    if (!this.extendedDayMonth()) {
      return;
    }
    this.extendedDaySaving.set(true);
    this.extendedDayError.set(null);
    request$.subscribe({
      next: () => {
        this.extendedDaySaving.set(false);
        this.version.update((v) => v + 1);
      },
      error: (error: HttpErrorResponse) => {
        this.extendedDaySaving.set(false);
        this.extendedDayError.set(errorMessage(error));
      },
    });
  }

  protected recordLatePickup(): void {
    if (!this.lateDate() || !this.lateTime()) {
      this.lateError.set('יש לבחור תאריך ושעת איסוף.');
      return;
    }
    this.lateSaving.set(true);
    this.lateError.set(null);
    this.api
      .recordLatePickup(this.id(), {
        pickupDate: this.lateDate(),
        pickedUpAt: `${this.lateTime()}:00`,
        notes: this.lateNotes().trim() || null,
      })
      .subscribe({
        next: () => {
          this.lateSaving.set(false);
          this.lateTime.set('');
          this.lateNotes.set('');
          this.version.update((v) => v + 1);
        },
        error: (error: HttpErrorResponse) => {
          this.lateSaving.set(false);
          this.lateError.set(errorMessage(error));
        },
      });
  }

  protected deleteLatePickup(latePickupId: number): void {
    this.api.deleteLatePickup(this.id(), latePickupId).subscribe({
      next: () => this.version.update((v) => v + 1),
      error: (error: HttpErrorResponse) => this.lateError.set(errorMessage(error, 'המחיקה נכשלה.')),
    });
  }

  protected setCampDays(value: string): void {
    const days = Number(value);
    this.campDays.set(Number.isInteger(days) && days >= 0 ? days : 0);
  }
}
