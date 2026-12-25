import { CurrencyPipe, DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, computed, effect, inject, input, numberAttribute, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { Observable, catchError, of } from 'rxjs';
import { RegistrationRow, RegistrationsOverview } from '../../core/api.models';
import { ApiService } from '../../core/api.service';
import { KindergartenStore } from '../../core/kindergarten-store';
import { ThemeService } from '../../core/theme.service';
import { errorMessage } from '../../shared/late-pickup';

/** "yyyy-MM-dd" of today. */
function today(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

/**
 * Registration for a school year in one kindergarten: places, deposits, signed
 * forms and the waiting list. A child is registered only after the deposit is
 * paid and the registration form is signed; until the due date the place is held. A child from the waiting list gets a free place
 * only after the manager checked that the parents still want it.
 */
@Component({
  selector: 'app-registration',
  imports: [RouterLink, DatePipe, CurrencyPipe],
  templateUrl: './registration.html',
})
export class RegistrationPage {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly store = inject(KindergartenStore);

  readonly kindergartenId = input.required({ transform: numberAttribute });
  readonly schoolYearId = input.required({ transform: numberAttribute });

  protected readonly kindergarten = computed(() => this.store.list()?.find((k) => k.id === this.kindergartenId()));
  protected readonly years = toSignal(this.api.getSchoolYears().pipe(catchError(() => of([]))), { initialValue: [] });

  protected readonly overview = signal<RegistrationsOverview | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);

  /** The row whose action waits for a second click: "cancel" or "offer" (asks about the parents first). */
  protected readonly confirming = signal<{ id: number; action: 'cancel' | 'offer' } | null>(null);
  /** Dates typed in the rows, by registration id. */
  protected readonly paidDates = signal<Record<number, string>>({});
  protected readonly dueDates = signal<Record<number, string>>({});

  protected readonly pending = computed(() => this.overview()?.rows.filter((r) => r.status === 'Pending') ?? []);
  protected readonly registered = computed(() => this.overview()?.rows.filter((r) => r.status === 'Registered') ?? []);
  protected readonly waitlist = computed(() => this.overview()?.rows.filter((r) => r.status === 'Waitlist') ?? []);
  protected readonly percentTaken = computed(() => {
    const p = this.overview()?.places;
    return p && p.capacity > 0 ? Math.min(100, Math.round((p.taken / p.capacity) * 100)) : 0;
  });

  protected readonly today = today();

  constructor() {
    const theme = inject(ThemeService);
    effect(() => theme.useKindergartenColor(this.kindergarten()?.themeColor));
    inject(DestroyRef).onDestroy(() => theme.reset());

    effect(() => this.run(this.api.getRegistrations(this.kindergartenId(), this.schoolYearId())));
  }

  protected chooseYear(id: number): void {
    this.router.navigate(['/kindergartens', this.kindergartenId(), 'registration', id]);
  }

  protected paidDate(r: RegistrationRow): string {
    return this.paidDates()[r.id] ?? this.today;
  }

  protected dueDate(r: RegistrationRow): string {
    return this.dueDates()[r.id] ?? '';
  }

  protected setPaidDate(r: RegistrationRow, value: string): void {
    this.paidDates.update((d) => ({ ...d, [r.id]: value }));
  }

  protected setDueDate(r: RegistrationRow, value: string): void {
    this.dueDates.update((d) => ({ ...d, [r.id]: value }));
  }

  protected isConfirming(r: RegistrationRow, action: 'cancel' | 'offer'): boolean {
    const c = this.confirming();
    return c?.id === r.id && c.action === action;
  }

  protected markPaid(r: RegistrationRow): void {
    this.run(this.api.markDepositPaid(r.id, this.paidDate(r)));
  }

  protected extend(r: RegistrationRow): void {
    const due = this.dueDate(r);
    if (!due) {
      this.error.set('יש לבחור תאריך יעד חדש.');
      return;
    }
    this.run(this.api.extendDueDate(r.id, due));
  }

  protected cancel(r: RegistrationRow): void {
    this.run(this.api.cancelRegistration(r.id));
  }

  protected move(r: RegistrationRow, up: boolean): void {
    this.run(this.api.moveInWaitlist(r.id, up));
  }

  protected offerPlace(r: RegistrationRow): void {
    this.run(this.api.offerPlace(r.id));
  }

  private run(call: Observable<RegistrationsOverview>): void {
    this.busy.set(true);
    this.error.set(null);
    this.confirming.set(null);
    call.subscribe({
      next: (overview) => {
        this.busy.set(false);
        this.overview.set(overview);
      },
      error: (e: HttpErrorResponse) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }
}
