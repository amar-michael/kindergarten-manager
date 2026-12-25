import { Injectable, computed, inject, signal } from '@angular/core';
import { KindergartenSummary, SchoolYearInfo } from './api.models';
import { ApiService } from './api.service';

/**
 * The kindergartens and the school years, shared by the side menu and the pages,
 * so that a change (a new color, a kindergarten made active) shows everywhere
 * after reload().
 */
@Injectable({ providedIn: 'root' })
export class KindergartenStore {
  private readonly api = inject(ApiService);

  /** undefined while loading; [] if loading failed. */
  readonly list = signal<KindergartenSummary[] | undefined>(undefined);
  readonly failed = signal(false);
  readonly years = signal<SchoolYearInfo[]>([]);

  readonly currentYear = computed(() => this.years().find((y) => y.isCurrent));
  /** The year after the current one, once it was opened (the planning year). */
  readonly nextYear = computed(() => {
    const current = this.currentYear();
    return current ? this.years().find((y) => y.startYear === current.startYear + 1) : undefined;
  });

  /** Active in the current school year. */
  readonly current = computed(() => this.activeIn(this.currentYear()?.id));
  /** Not active this year, but active in the planning year: opening next year. */
  readonly planning = computed(() => {
    const current = this.currentYear()?.id;
    return this.activeIn(this.nextYear()?.id).filter((k) => current === undefined || !k.schoolYearIds.includes(current));
  });
  /** Active in neither year. */
  readonly inactive = computed(() => {
    const ids = [this.currentYear()?.id, this.nextYear()?.id];
    return (this.list() ?? []).filter((k) => !k.schoolYearIds.some((y) => ids.includes(y)));
  });

  constructor() {
    this.reload();
  }

  /** The kindergartens active in a school year. */
  activeIn(schoolYearId: number | null | undefined): KindergartenSummary[] {
    return schoolYearId == null ? [] : (this.list() ?? []).filter((k) => k.schoolYearIds.includes(schoolYearId));
  }

  reload(): void {
    this.api.getKindergartens().subscribe({
      next: (list) => {
        this.failed.set(false);
        this.list.set(list);
      },
      error: () => {
        this.failed.set(true);
        this.list.set([]);
      },
    });
    this.api.getSchoolYears().subscribe({ next: (years) => this.years.set(years), error: () => this.years.set([]) });
  }
}
