import { Component, computed, effect, inject, input, output, signal } from '@angular/core';
import { forkJoin } from 'rxjs';
import { CALENDAR_KIND_TEXT, CalendarDayInfo, CalendarEventInfo, DayHoursInfo } from '../core/api.models';
import { ApiService } from '../core/api.service';
import { dateRange } from '../pages/settings/calendar-card';

const MONTHS = ['ינואר', 'פברואר', 'מרץ', 'אפריל', 'מאי', 'יוני', 'יולי', 'אוגוסט', 'ספטמבר', 'אוקטובר', 'נובמבר', 'דצמבר'];
const DAY_LETTERS = ['א', 'ב', 'ג', 'ד', 'ה', 'ו', 'ש'];

interface Day {
  n: number;
  iso: string;
  hebrew: string;
  /** A Jewish holiday or Israeli day (not an international day), to mark the date. */
  holiday: boolean;
  kind: string | null;
  closed: boolean;
  today: boolean;
  title: string;
}

function iso(y: number, m: number, d: number): string {
  return `${y}-${String(m + 1).padStart(2, '0')}-${String(d).padStart(2, '0')}`;
}

/**
 * The month of a kindergarten as a small calendar: holidays, camp days and special days
 * from its holiday calendar (its own or the general one), the days it is closed in grey,
 * and today marked. Moving between the months of the school year.
 */
import { Collapsible } from './collapsible';

@Component({
  selector: 'app-month-calendar',
  imports: [Collapsible],
  template: `
    <div class="card card-ornate gan-accent shadow-sm mb-4" collapsible="gan-month">
      <div class="card-header month-header d-flex flex-wrap align-items-center gap-2">
        <!-- In Hebrew the earlier month is on the right -->
        <button type="button" class="btn btn-sm btn-outline-secondary month-arrow" (click)="move(-1)" [disabled]="!canMove(-1)"
                aria-label="החודש הקודם" title="החודש הקודם">
          <svg viewBox="0 0 16 16" width="14" height="14" aria-hidden="true"><path d="M6 3l5 5-5 5" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/></svg>
        </button>
        <span class="month-title">
          <span class="fw-semibold d-block">{{ monthName() }}</span>
          @if (hebrewMonths()) { <span class="small text-body-secondary d-block">{{ hebrewMonths() }}</span> }
        </span>
        <button type="button" class="btn btn-sm btn-outline-secondary month-arrow" (click)="move(1)" [disabled]="!canMove(1)"
                aria-label="החודש הבא" title="החודש הבא">
          <svg viewBox="0 0 16 16" width="14" height="14" aria-hidden="true"><path d="M10 3l-5 5 5 5" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/></svg>
        </button>
        @if (!isCurrentMonth()) {
          <button type="button" class="btn btn-sm btn-outline-primary" (click)="goToday()">חזרה להיום</button>
        }
        @if (events().length || allEvents().length) {
          <a class="btn btn-sm btn-outline-primary ms-auto" [href]="pdfUrl()" target="_blank" rel="noopener">הורדת לוח החופשות (PDF)</a>
        }
      </div>
      <div class="card-body">
        <div class="row g-4">
          <div class="col-md-5">
            <div class="month-grid" role="grid" [attr.aria-label]="monthName()">
              @for (l of letters; track l) { <div class="month-head">{{ l }}</div> }
              @for (b of blanks(); track $index) { <div></div> }
              @for (d of days(); track d.iso) {
                <div class="month-day" [class]="'month-day ' + (d.kind ? 'calendar-' + d.kind : d.closed ? 'month-closed' : '')"
                     [class.month-today]="d.today" [class.month-holiday]="d.holiday" [title]="d.title"
                     [attr.aria-current]="d.today ? 'date' : null">
                  <span class="month-n">{{ d.n }}</span>
                  <span class="month-heb">{{ d.hebrew }}</span>
                </div>
              }
            </div>
          </div>
          <div class="col-md-7">
            @if (events().length) {
              <div class="small text-body-secondary mb-2">החודש:</div>
              <ul class="list-unstyled mb-0">
                @for (e of events(); track e.id) {
                  <li class="mb-2 d-flex flex-wrap align-items-center gap-2">
                    <span class="badge calendar-kind" [class]="'badge calendar-kind calendar-' + e.kind">{{ kindText[e.kind] }}</span>
                    <span class="fw-semibold">{{ e.title }}</span>
                    <span class="small text-body-secondary">{{ dateRange(e.fromDate, e.toDate) }}</span>
                    @if (e.notes) { <span class="small text-body-secondary">· {{ e.notes }}</span> }
                  </li>
                }
              </ul>
            } @else if (loaded()) {
              <p class="text-body-secondary small mb-0">
                @if (hasCalendar()) { אין חופשות או ימי קייטנה בחודש הזה. }
                @else { עוד לא הוכנס לוח חופשות לשנה הזו. מכניסים אותו בדף ההגדרות. }
              </p>
            }
            @if (specialDays().length) {
              <div class="small text-body-secondary mt-3 mb-2">חגים וימים מיוחדים:</div>
              <ul class="list-unstyled mb-0 special-list">
                @for (s of specialDays(); track s.key) {
                  <li class="d-flex align-items-baseline gap-2">
                    <span class="special-dot" [class]="'special-dot special-' + s.kind" aria-hidden="true"></span>
                    <span>{{ s.name }}</span>
                    <span class="small text-body-secondary">{{ s.when }}</span>
                  </li>
                }
              </ul>
            }
          </div>
        </div>
      </div>
    </div>
  `,
  styles: `
    .month-header { padding-left: 3rem; }   /* room for the corner ornament */
    .month-arrow { display: inline-flex; align-items: center; justify-content: center; width: 2rem; height: 2rem; padding: 0; border-radius: 50%; }
    .month-title { min-width: 7.5rem; text-align: center; font-size: 1.05rem; }
    .month-grid { display: grid; grid-template-columns: repeat(7, 1fr); gap: 3px; max-width: 380px; }
    .month-head { text-align: center; font-size: 0.75rem; color: #888; }
    .month-day { position: relative; display: flex; flex-direction: column; align-items: center; line-height: 1.1;
                 padding: 0.25rem 0 0.2rem; border-radius: 0.35rem; background: #fff; border: 1px solid #f0e8d6; }
    .month-n { font-size: 0.9rem; }
    .month-heb { font-size: 0.68rem; opacity: 0.7; }
    /* A Jewish holiday or Israeli day: a small gold dot in the corner */
    .month-holiday::after { content: ''; position: absolute; top: 3px; left: 3px; width: 6px; height: 6px; border-radius: 50%; background: #c9a13b; }
    .special-list li { margin-bottom: 0.3rem; }
    .special-dot { display: inline-block; width: 8px; height: 8px; border-radius: 50%; flex: none; transform: translateY(-1px); }
    .special-Jewish { background: #c9a13b; }
    .special-Israeli { background: #3b6fb6; }
    .special-International { background: #9aa5b1; }
    .month-closed { background: #eee; color: #999; border-color: #eee; }
    .month-day.calendar-Holiday { background: #f2c6c2; color: #8a2e25; border-color: #f2c6c2; }
    .month-day.calendar-Camp { background: #f5e1a4; color: #7a5f1f; border-color: #f5e1a4; }
    .month-day.calendar-Special { background: #cfe0f2; color: #24527a; border-color: #cfe0f2; }
    .month-today { outline: 2px solid var(--theme-600, #a8873a); outline-offset: 1px; font-weight: 700; }
  `,
})
export class MonthCalendar {
  private readonly api = inject(ApiService);
  readonly kindergartenId = input.required<number>();
  readonly schoolYearId = input.required<number>();
  /** The year in which the school year starts, e.g. 2026. */
  readonly startYear = input.required<number>();
  /** The month shown changed: yyyy-mm-01. */
  readonly monthChange = output<string>();

  protected readonly letters = DAY_LETTERS;
  protected readonly kindText = CALENDAR_KIND_TEXT;
  protected readonly dateRange = dateRange;

  private readonly today = new Date();
  private readonly todayIso = iso(this.today.getFullYear(), this.today.getMonth(), this.today.getDate());
  /** The month shown: year and month (0 = January). */
  protected readonly month = signal({ y: this.today.getFullYear(), m: this.today.getMonth() });
  protected readonly allEvents = signal<CalendarEventInfo[]>([]);
  private readonly openDays = signal<Set<number>>(new Set([0, 1, 2, 3, 4]));
  /** Hebrew dates and holidays of the month shown, by date. */
  private readonly hebrewDays = signal<Map<string, CalendarDayInfo>>(new Map());
  protected readonly loaded = signal(false);
  protected readonly hasCalendar = signal(false);

  constructor() {
    effect(() => {
      const k = this.kindergartenId(), y = this.schoolYearId();
      this.loaded.set(false);
      forkJoin([this.api.getCalendar(y, k), this.api.getHours(k, y)]).subscribe(([c, hours]) => {
        this.allEvents.set(c.events);
        this.hasCalendar.set(c.id !== null);
        const open = new Set(hours.filter((h: DayHoursInfo) => h.isOpen).map((h) => h.dayOfWeek));
        this.openDays.set(open.size ? open : new Set([0, 1, 2, 3, 4]));
        this.loaded.set(true);
      });
    });

    effect(() => {
      const from = this.first(), to = this.last();
      this.monthChange.emit(from);
      this.api.getCalendarDays(from, to).subscribe({
        next: (days) => this.hebrewDays.set(new Map(days.map((d) => [d.date.slice(0, 10), d]))),
        error: () => this.hebrewDays.set(new Map()),
      });
    });
  }

  /** The Hebrew months of the month shown: "כסלו–טבת תשפ״ז". */
  protected readonly hebrewMonths = computed(() => {
    const days = [...this.hebrewDays().values()];
    if (!days.length) return '';
    const year = (d: CalendarDayInfo) => d.hebrewDate.split(' ').pop()!;
    const a = days[0], b = days[days.length - 1];
    if (a.hebrewMonth === b.hebrewMonth) return `${a.hebrewMonth} ${year(b)}`;
    return year(a) === year(b) ? `${a.hebrewMonth}–${b.hebrewMonth} ${year(b)}` : `${a.hebrewMonth} ${year(a)}–${b.hebrewMonth} ${year(b)}`;
  });

  /**
   * The holidays and days of the month, one line each: a holiday of several days
   * (Hanukkah, Sukkot) is one line with its dates.
   */
  protected readonly specialDays = computed(() => {
    const lines: { key: string; name: string; kind: string; from: string; to: string }[] = [];
    for (const d of this.hebrewDays().values()) {
      for (const s of d.special) {
        // "חנוכה, נר ג" and "חול המועד סוכות" are grouped as one holiday.
        const name = s.name.startsWith('חנוכה') ? 'חנוכה' : s.name;
        const last = lines.find((l) => l.name === name && l.kind === s.kind && this.nextDay(l.to) === d.date.slice(0, 10));
        if (last) last.to = d.date.slice(0, 10);
        else lines.push({ key: `${name}-${d.date}`, name, kind: s.kind, from: d.date.slice(0, 10), to: d.date.slice(0, 10) });
      }
    }
    return lines.map((l) => ({ ...l, when: dateRange(l.from, l.to) }));
  });

  private nextDay(date: string): string {
    const d = new Date(`${date}T00:00:00`);
    d.setDate(d.getDate() + 1);
    return iso(d.getFullYear(), d.getMonth(), d.getDate());
  }

  protected readonly monthName = computed(() => `${MONTHS[this.month().m]} ${this.month().y}`);
  protected readonly isCurrentMonth = computed(() => this.month().y === this.today.getFullYear() && this.month().m === this.today.getMonth());
  protected readonly blanks = computed(() => new Array(new Date(this.month().y, this.month().m, 1).getDay()));

  private readonly first = computed(() => iso(this.month().y, this.month().m, 1));
  private readonly last = computed(() => iso(this.month().y, this.month().m, new Date(this.month().y, this.month().m + 1, 0).getDate()));

  /** The events that touch the month shown. */
  protected readonly events = computed(() => this.allEvents().filter((e) => e.toDate >= this.first() && e.fromDate <= this.last()));

  protected readonly days = computed<Day[]>(() => {
    const { y, m } = this.month();
    const count = new Date(y, m + 1, 0).getDate();
    const events = this.events();
    return Array.from({ length: count }, (_, i) => {
      const date = iso(y, m, i + 1);
      // On a date with more than one: a holiday (closed) wins, then a camp day, then a special day.
      const here = events.filter((e) => e.fromDate <= date && e.toDate >= date);
      const main = here.find((e) => e.kind === 'Holiday') ?? here.find((e) => e.kind === 'Camp') ?? here[0];
      const hebrew = this.hebrewDays().get(date);
      const holidays = (hebrew?.special ?? []).filter((s) => s.kind !== 'International');
      return {
        n: i + 1, iso: date, kind: main?.kind ?? null,
        hebrew: hebrew?.hebrewDay ?? '',
        holiday: holidays.length > 0,
        closed: !this.openDays().has(new Date(y, m, i + 1).getDay()),
        today: date === this.todayIso,
        title: [hebrew?.hebrewDate, ...here.map((e) => e.title), ...(hebrew?.special ?? []).map((s) => s.name), date === this.todayIso ? 'היום' : '']
          .filter(Boolean).join(' · '),
      };
    });
  });

  /** Only the months of the school year: September to August. */
  protected canMove(step: number): boolean {
    const { y, m } = this.month();
    const index = (y - this.startYear()) * 12 + m - 8 + step;   // 0 = September
    return index >= 0 && index <= 11;
  }

  protected move(step: number): void {
    if (this.canMove(step)) {
      this.month.update(({ y, m }) => ({ y: m + step < 0 ? y - 1 : m + step > 11 ? y + 1 : y, m: (m + step + 12) % 12 }));
    }
  }

  /** The holiday calendar of this kindergarten (its own or the general one), as it is now. */
  protected pdfUrl(): string {
    return this.api.calendarPdfUrl(this.schoolYearId(), this.kindergartenId());
  }

  protected goToday(): void {
    this.month.set({ y: this.today.getFullYear(), m: this.today.getMonth() });
  }
}
