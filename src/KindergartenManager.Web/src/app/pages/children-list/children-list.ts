import { DatePipe } from '@angular/common';
import { Component, DestroyRef, computed, effect, inject, input, numberAttribute, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, combineLatest, of, switchMap } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { KindergartenStore } from '../../core/kindergarten-store';
import { ThemeService } from '../../core/theme.service';
import { ColorPicker } from '../../shared/color-picker';
import { monogram } from '../../shared/kindergarten-color';
import { MonthCalendar } from '../../shared/month-calendar';
import { MonthStaff } from '../../shared/month-staff';

@Component({
  selector: 'app-children-list',
  imports: [RouterLink, DatePipe, ColorPicker, MonthCalendar, MonthStaff],
  templateUrl: './children-list.html',
})
export class ChildrenList {
  private readonly api = inject(ApiService);
  private readonly store = inject(KindergartenStore);

  /** From the route: /kindergartens/:kindergartenId */
  readonly kindergartenId = input.required({ transform: numberAttribute });

  protected readonly includeLeft = signal(false);
  protected readonly failed = signal(false);

  private readonly kindergartens = computed(() => this.store.list() ?? []);
  protected readonly kindergarten = computed(() =>
    this.kindergartens().find((k) => k.id === this.kindergartenId()),
  );

  protected readonly monogram = monogram;
  protected readonly pickerOpen = signal(false);
  protected readonly colorError = signal(false);

  /** The color chosen in this visit, before the list is loaded again. undefined = not changed. */
  private readonly chosenColor = signal<string | null | undefined>(undefined);
  protected readonly themeColor = computed(() => {
    const chosen = this.chosenColor();
    return chosen !== undefined ? chosen : (this.kindergarten()?.themeColor ?? null);
  });

  constructor() {
    // The whole page takes the shades of the kindergarten's color.
    const theme = inject(ThemeService);
    effect(() => theme.useKindergartenColor(this.themeColor()));
    inject(DestroyRef).onDestroy(() => theme.reset());
  }

  /** Shows the new color at once, and goes back if saving fails. */
  protected saveColor(color: string | null): void {
    const previous = this.themeColor();
    this.chosenColor.set(color);
    this.colorError.set(false);
    this.api.updateKindergartenColor(this.kindergartenId(), color).subscribe({
      next: () => this.store.reload(),   // the side menu shows the new color too
      error: () => {
        this.chosenColor.set(previous);
        this.colorError.set(true);
      },
    });
  }

  private readonly schoolYears = toSignal(this.api.getSchoolYears().pipe(catchError(() => of([]))), { initialValue: [] });

  /** This school year, for the registration page. */
  /** The month shown in the calendar, for the staff counter: yyyy-mm-01. */
  protected readonly shownMonth = signal<string | null>(null);

  protected readonly currentYear = computed(() => this.schoolYears().find((y) => y.isCurrent));

  /**
   * Years with renewals to approve: the next year once it is opened, and this
   * year while some children are waiting for renewal.
   */
  protected readonly renewalYears = computed(() => {
    const current = this.schoolYears().find((y) => y.isCurrent);
    const waiting = (this.children() ?? []).some((c) => c.needsRenewal);
    const activeYears = this.kindergarten()?.schoolYearIds ?? [];
    return this.schoolYears().filter((y) =>
      activeYears.includes(y.id) && (current ? y.startYear > current.startYear || (y.id === current.id && waiting) : false),
    );
  });

  /** Reloads whenever the kindergarten or the "include children who left" switch changes. */
  protected readonly children = toSignal(
    combineLatest([toObservable(this.kindergartenId), toObservable(this.includeLeft)]).pipe(
      switchMap(([id, includeLeft]) =>
        this.api.getChildren(id, includeLeft).pipe(
          catchError(() => {
            this.failed.set(true);
            return of([]);
          }),
        ),
      ),
    ),
  );
}
