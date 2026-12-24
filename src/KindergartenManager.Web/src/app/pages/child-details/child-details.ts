import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, effect, inject, input, numberAttribute, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, combineLatest, debounceTime, of, switchMap } from 'rxjs';
import { ChargePreview, ChildDetails, ValidationProblem } from '../../core/api.models';
import { ApiService } from '../../core/api.service';
import { ThemeService } from '../../core/theme.service';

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

  /** Month chosen for starting or stopping the 16:30 addition. */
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

  /** Recalculated by the server's billing rules whenever the month or camp days change. */
  protected readonly preview = toSignal<ChargePreview | null>(
    combineLatest([toObservable(this.id), toObservable(this.month), toObservable(this.campDays), toObservable(this.version)]).pipe(
      debounceTime(250),
      switchMap(([id, month, campDays]) =>
        month ? this.api.getChargePreview(id, month, campDays).pipe(catchError(() => of(null))) : of(null),
      ),
    ),
  );

  protected readonly discountLabels: Record<string, string> = {
    None: 'ללא',
    Fixed: 'סכום קבוע',
    Percent: 'אחוזים',
  };

  /** True if the child has a 16:30 period that has not been stopped. */
  protected hasOpenExtendedDay(child: ChildDetails): boolean {
    return child.extendedDays.some((p) => p.toMonth === null);
  }

  protected startExtendedDay(): void {
    this.saveExtendedDay(this.api.startExtendedDay(this.id(), this.extendedDayMonth()));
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
        const problem = error.error as ValidationProblem | null;
        const first = problem?.errors ? Object.values(problem.errors)[0]?.[0] : undefined;
        this.extendedDayError.set(first ?? 'השמירה נכשלה. נסו שוב.');
      },
    });
  }

  protected setCampDays(value: string): void {
    const days = Number(value);
    this.campDays.set(Number.isInteger(days) && days >= 0 ? days : 0);
  }
}
