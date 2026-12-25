import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, OnInit, computed, effect, inject, input, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { DayHoursInfo, FormTemplateInfo, LatePickupOptionInfo, SchoolYearInfo, SettingItem, KindergartenContractDetails } from '../../core/api.models';
import { ApiService } from '../../core/api.service';
import { KindergartenStore } from '../../core/kindergarten-store';
import { ThemeService } from '../../core/theme.service';
import { DAY_NAMES, errorMessage, hhmm } from '../../shared/late-pickup';
import { kindergartenStyle } from '../../shared/kindergarten-color';
import { FormText } from '../../shared/form-text';
import { OperatorCard } from './operator-card';
import { CalendarCard } from './calendar-card';
import { StaffCard } from './staff-card';

/** A tier row being edited. id null = a new row that was not saved yet. */
interface TierRow {
  id: number | null;
  name: string;
  minutesAfterClose: number;
  monthlyPrice: number;
}

/** A day row being edited. Times are "HH:mm". */
interface DayRow {
  dayOfWeek: number;
  isOpen: boolean;
  openTime: string;
  closeTime: string;
  latePickupAllowed: boolean;
}

/**
 * The settings page, for each school year: general defaults, and each
 * kindergarten's own values, late pickup tiers and opening hours.
 * A new school year is opened here, as a copy of the latest one.
 * Later (stage 5) the general part is for the general manager only, and a
 * kindergarten manager sees only her kindergarten.
 */
import { Collapsible } from '../../shared/collapsible';

@Component({
  selector: 'app-settings',
  imports: [FormText, OperatorCard, CalendarCard, StaffCard, Collapsible],
  templateUrl: './settings.html',
})
export class SettingsPage implements OnInit {
  private readonly api = inject(ApiService);

  /** From the address, to open the settings of a kindergarten: /settings?ganId=1&schoolYear=1&section=staff */
  readonly ganId = input<string>();
  readonly schoolYear = input<string>();
  readonly section = input<string>();

  ngOnInit(): void {
    const k = Number(this.ganId()), y = Number(this.schoolYear());
    if (k > 0) this.scope.set(k);
    if (y > 0) this.yearId.set(y);
    const section = this.section();
    if (section) this.scrollTo(section);
  }

  /** Scrolls to a card once it is shown (it appears after the data is loaded). */
  private scrollTo(id: string, tries = 30): void {
    const el = document.getElementById(id);
    if (el) {
      el.querySelector('.card.is-collapsed')?.classList.remove('is-collapsed');   // a folded card is opened
      el.scrollIntoView({ behavior: 'smooth', block: 'center' });
      el.classList.add('flash-highlight');
      setTimeout(() => el.classList.remove('flash-highlight'), 2000);
    } else if (tries > 0) {
      setTimeout(() => this.scrollTo(id, tries - 1), 150);
    }
  }

  protected readonly dayNames = DAY_NAMES;
  protected readonly ganStyle = kindergartenStyle;

  private readonly store = inject(KindergartenStore);
  /** All the kindergartens, to choose which are active in the year. */
  protected readonly allKindergartens = computed(() => this.store.list() ?? []);
  /** The kindergartens active in the chosen year: only they have settings for it. */
  protected readonly kindergartens = computed(() => this.store.activeIn(this.yearId()));
  protected readonly activeSaving = signal<number | null>(null);

  protected readonly years = signal<SchoolYearInfo[]>([]);
  /** The school year being edited. */
  protected readonly yearId = signal<number | null>(null);
  protected readonly year = computed(() => this.years().find((y) => y.id === this.yearId()));
  /** The latest year, and whether the next one can be opened (only one year ahead of today). */
  protected readonly latestYear = computed(() => this.years().at(-1));
  protected readonly canOpenNext = computed(() => {
    const latest = this.latestYear();
    const current = this.years().find((y) => y.isCurrent);
    return !!latest && (!current || latest.startYear <= current.startYear);
  });
  protected readonly opening = signal(false);

  /** null = the general defaults; otherwise a kindergarten's id. */
  protected readonly scope = signal<number | null>(null);
  protected readonly kindergarten = computed(() => this.kindergartens().find((k) => k.id === this.scope()));

  protected readonly settings = signal<SettingItem[]>([]);
  /** Values typed but not saved yet, by key. '' = empty. */
  protected readonly drafts = signal<Record<string, string>>({});
  protected readonly savedKey = signal<string | null>(null);

  protected readonly tiers = signal<TierRow[]>([]);
  /** For a kindergarten: it has no tiers of its own, so the defaults apply. */
  protected readonly usesDefaultTiers = signal(false);
  protected readonly defaultTiers = signal<LatePickupOptionInfo[]>([]);

  protected readonly days = signal<DayRow[]>([]);
  protected readonly hoursSaved = signal(false);

  protected readonly error = signal<string | null>(null);

  /** The registration form of the year (the kindergarten's own, or the general one). */
  protected readonly template = signal<FormTemplateInfo | null>(null);
  protected readonly templateTitle = signal('');
  protected readonly templateBody = signal('');
  protected readonly templateSaved = signal(false);
  protected readonly templateDirty = computed(() => {
    const t = this.template();
    return !!t && (t.title !== this.templateTitle() || t.body !== this.templateBody());
  });
  /** The kindergarten's details for the contract (not by year): address and operator. */
  protected readonly contract = signal<KindergartenContractDetails>({ address: null, operatorName: null, operatorNationalId: null });
  protected readonly contractSaved = signal(false);
  protected readonly contractError = signal<string | null>(null);

  protected setContract(field: keyof KindergartenContractDetails, value: string): void {
    this.contract.update((c) => ({ ...c, [field]: value || null }));
    this.contractSaved.set(false);
  }

  protected saveContract(): void {
    const scope = this.scope();
    if (scope === null) {
      return;
    }
    this.contractError.set(null);
    this.api.saveContractDetails(scope, this.contract()).subscribe({
      next: (d) => {
        this.contract.set({ ...d });
        this.contractSaved.set(true);
      },
      error: (e: HttpErrorResponse) => {
        const errors = e.error?.errors as Record<string, string[]> | undefined;
        this.contractError.set(errors ? Object.values(errors)[0][0] : errorMessage(e, 'השמירה נכשלה.'));
      },
    });
  }

  /** What the parents will see; fields are shown marked, as {{שם הילד}}. */
  protected readonly templatePreview = computed(() => this.templateBody());

  constructor() {
    const theme = inject(ThemeService);
    this.loadYears();
    effect(() => {
      const yearId = this.yearId();
      if (yearId !== null) {
        this.load(yearId, this.scope());
      }
    });
    effect(() => theme.useKindergartenColor(this.kindergarten()?.themeColor));

    effect(() => {
      const yearId = this.yearId();
      if (yearId !== null) {
        this.loadTemplate(yearId, this.scope());
      }
    });

    effect(() => {
      const scope = this.scope();
      this.contractSaved.set(false);
      this.contractError.set(null);
      if (scope !== null) {
        this.api.getContractDetails(scope).subscribe((d) => this.contract.set({ ...d }));
      }
    });

    // A kindergarten that is not active in the chosen year has no settings for it.
    effect(() => {
      const scope = this.scope();
      if (scope !== null && this.store.list() && !this.kindergartens().some((k) => k.id === scope)) {
        this.scope.set(null);
      }
    });
    inject(DestroyRef).onDestroy(() => theme.reset());
  }

  private loadYears(selectId?: number): void {
    this.api.getSchoolYears().subscribe({
      next: (years) => {
        this.years.set(years);
        const chosen = selectId ?? this.yearId() ?? years.find((y) => y.isCurrent)?.id ?? years.at(-1)?.id ?? null;
        this.yearId.set(chosen);
      },
      error: (e) => this.fail(e),
    });
  }

  protected isActiveInYear(kindergartenId: number): boolean {
    return this.kindergartens().some((k) => k.id === kindergartenId);
  }

  /** Makes a kindergarten active or not active in the chosen year. */
  protected setActive(kindergartenId: number, active: boolean, box: HTMLInputElement): void {
    const yearId = this.yearId();
    if (yearId === null) {
      return;
    }
    this.activeSaving.set(kindergartenId);
    this.error.set(null);
    this.api.setKindergartenActive(yearId, kindergartenId, active).subscribe({
      next: () => {
        this.activeSaving.set(null);
        this.store.reload();
      },
      error: (e) => {
        this.activeSaving.set(null);
        box.checked = !active;   // not changed: back as it was
        this.fail(e);
      },
    });
  }

  /** Opens the next school year as a copy of the latest one, and shows it. */
  protected openNextYear(): void {
    this.opening.set(true);
    this.api.openNextSchoolYear().subscribe({
      next: (year) => {
        this.opening.set(false);
        this.loadYears(year.id);
        this.store.reload();   // the new year's kindergartens, and the side menu
      },
      error: (e) => {
        this.opening.set(false);
        this.fail(e);
      },
    });
  }

  /** The label of the year after a start year, e.g. "תשפ״ח (2027–2028)" is shown by the server once opened. */
  protected nextYearLabel(): string {
    const latest = this.latestYear();
    // Left-to-right isolate marks keep "2027–2028" in order on a right-to-left page.
    return latest ? `\u2066${latest.startYear + 1}–${latest.startYear + 2}\u2069` : '';
  }

  private load(yearId: number, scope: number | null): void {
    this.error.set(null);
    this.drafts.set({});
    this.savedKey.set(null);
    this.hoursSaved.set(false);
    this.api.getSettings(yearId, scope).subscribe({ next: (s) => this.settings.set(s), error: (e) => this.fail(e) });
    this.loadTiers(yearId, scope);

    if (scope === null) {
      this.days.set([]);
      return;
    }
    this.api.getHours(scope, yearId).subscribe({
      next: (days) => this.days.set(days.map(toDayRow)),
      error: (e) => this.fail(e),
    });
  }

  private loadTiers(yearId: number, scope: number | null): void {
    this.api.getLatePickupOptions(yearId, scope).subscribe({
      next: (options) => {
        this.tiers.set(options.map((o) => ({ id: o.id, name: o.name, minutesAfterClose: o.minutesAfterClose, monthlyPrice: o.monthlyPrice })));
        this.usesDefaultTiers.set(scope !== null && options.length === 0);
      },
      error: (e) => this.fail(e),
    });
    if (scope !== null) {
      this.api.getLatePickupOptions(yearId, null).subscribe((d) => this.defaultTiers.set(d));
    }
  }

  // ---- Prices and rules ----

  protected draft(item: SettingItem): string {
    const typed = this.drafts()[item.key];
    if (typed !== undefined) {
      return typed;
    }
    const value = this.scope() === null ? item.generalValue : item.kindergartenValue;
    return value === null ? '' : String(value);
  }

  protected setDraft(key: string, value: string): void {
    this.drafts.update((d) => ({ ...d, [key]: value }));
  }

  protected isDirty(item: SettingItem): boolean {
    return this.drafts()[item.key] !== undefined;
  }

  protected saveSetting(item: SettingItem): void {
    const text = this.draft(item).trim();
    const value = text === '' ? null : Number(text);
    if (value !== null && (!Number.isFinite(value) || value < 0)) {
      this.error.set(`ערך לא תקין: ${item.label}`);
      return;
    }
    this.saveValue(item.key, value);
  }

  /** Back to the general value, for a kindergarten. */
  protected useGeneral(item: SettingItem): void {
    this.saveValue(item.key, null);
  }

  private saveValue(key: string, value: number | null): void {
    const scope = this.scope();
    const yearId = this.yearId()!;
    this.api.saveSetting(key, yearId, scope, value).subscribe({
      next: () => {
        this.savedKey.set(key);
        this.drafts.update(({ [key]: _, ...rest }) => rest);
        this.api.getSettings(yearId, scope).subscribe((s) => this.settings.set(s));
      },
      error: (e) => this.fail(e),
    });
  }

  // ---- Late pickup tiers ----

  protected addTier(): void {
    this.tiers.update((t) => [...t, { id: null, name: '', minutesAfterClose: 30, monthlyPrice: 0 }]);
    this.usesDefaultTiers.set(false);
  }

  /** Starts the kindergarten's own tiers from a copy of the defaults. */
  protected copyDefaultTiers(): void {
    this.tiers.set(this.defaultTiers().map((o) => ({ id: null, name: o.name, minutesAfterClose: o.minutesAfterClose, monthlyPrice: o.monthlyPrice })));
    this.usesDefaultTiers.set(false);
  }

  protected updateTier(index: number, change: Partial<TierRow>): void {
    this.tiers.update((t) => t.map((row, i) => (i === index ? { ...row, ...change } : row)));
  }

  protected saveTier(index: number): void {
    const row = this.tiers()[index];
    if (!row.name.trim() || row.minutesAfterClose < 1) {
      this.error.set('לכל מדרגה צריך שם ומספר דקות.');
      return;
    }
    const request = { schoolYearId: this.yearId()!, kindergartenId: this.scope(), name: row.name, minutesAfterClose: row.minutesAfterClose, monthlyPrice: row.monthlyPrice };
    const save$ = row.id === null ? this.api.createLatePickupOption(request) : this.api.updateLatePickupOption(row.id, request);
    save$.subscribe({
      next: (saved) => this.updateTier(index, { id: saved.id }),
      error: (e) => this.fail(e),
    });
  }

  protected removeTier(index: number): void {
    const row = this.tiers()[index];
    const done = () => {
      this.tiers.update((t) => t.filter((_, i) => i !== index));
      this.usesDefaultTiers.set(this.scope() !== null && this.tiers().length === 0);
    };
    if (row.id === null) {
      done();
      return;
    }
    this.api.deleteLatePickupOption(row.id).subscribe({ next: done, error: (e) => this.fail(e) });
  }

  // ---- Opening hours ----

  protected updateDay(index: number, change: Partial<DayRow>): void {
    this.hoursSaved.set(false);
    this.days.update((d) => d.map((row, i) => (i === index ? { ...row, ...change } : row)));
  }

  protected saveHours(): void {
    const scope = this.scope();
    const yearId = this.yearId();
    if (scope === null || yearId === null) {
      return;
    }
    const days: DayHoursInfo[] = this.days().map((d) => ({
      dayOfWeek: d.dayOfWeek,
      isOpen: d.isOpen,
      openTime: d.isOpen ? `${d.openTime}:00` : null,
      closeTime: d.isOpen ? `${d.closeTime}:00` : null,
      latePickupAllowed: d.isOpen && d.latePickupAllowed,
    }));
    this.api.saveHours(scope, yearId, days).subscribe({ next: () => this.hoursSaved.set(true), error: (e) => this.fail(e) });
  }

  // ---- The registration form ----

  private loadTemplate(yearId: number, kindergartenId: number | null): void {
    this.api.getFormTemplate(yearId, kindergartenId).subscribe({
      next: (t) => this.showTemplate(t),
      error: (e) => this.fail(e),
    });
  }

  private showTemplate(t: FormTemplateInfo): void {
    this.template.set(t);
    this.templateTitle.set(t.title);
    this.templateBody.set(t.body);
  }

  /** Puts a field, such as {{שם הילד}}, where the cursor is in the text. */
  protected insertField(field: string, box: HTMLTextAreaElement): void {
    const text = `{{${field}}}`;
    const start = box.selectionStart ?? box.value.length;
    const end = box.selectionEnd ?? start;
    this.templateBody.set(box.value.slice(0, start) + text + box.value.slice(end));
    setTimeout(() => {
      box.focus();
      box.setSelectionRange(start + text.length, start + text.length);
    });
  }

  /**
   * Saves the form. For a kindergarten that used the general form, this makes its
   * own form (starting from the general text).
   */
  protected saveTemplate(): void {
    const yearId = this.yearId();
    if (yearId === null) {
      return;
    }
    this.error.set(null);
    this.api.saveFormTemplate(yearId, this.scope(), this.templateTitle(), this.templateBody()).subscribe({
      next: (t) => {
        this.showTemplate(t);
        this.templateSaved.set(true);
        setTimeout(() => this.templateSaved.set(false), 2500);
      },
      error: (e) => this.fail(e),
    });
  }

  /** The kindergarten uses the general form of the year again. */
  protected useGeneralTemplate(): void {
    const yearId = this.yearId();
    const gan = this.scope();
    if (yearId === null || gan === null) {
      return;
    }
    this.api.deleteOwnFormTemplate(yearId, gan).subscribe({ next: (t) => this.showTemplate(t), error: (e) => this.fail(e) });
  }

  private fail(error: HttpErrorResponse): void {
    this.error.set(errorMessage(error));
  }
}

function toDayRow(d: DayHoursInfo): DayRow {
  return {
    dayOfWeek: d.dayOfWeek,
    isOpen: d.isOpen,
    openTime: hhmm(d.openTime) || '07:30',
    closeTime: hhmm(d.closeTime) || '16:00',
    latePickupAllowed: d.isOpen ? d.latePickupAllowed : true,
  };
}
