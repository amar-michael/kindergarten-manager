import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import {
  CALENDAR_KIND_TEXT, CalendarEventInfo, CalendarEventKind, CalendarInfo, CalendarRecipients, SaveCalendarEventRequest,
} from '../../core/api.models';
import { ApiService } from '../../core/api.service';
import { errorMessage } from '../../shared/late-pickup';

const DAY_LETTERS = ['א׳', 'ב׳', 'ג׳', 'ד׳', 'ה׳', 'ו׳', 'ש׳'];

/** "ו׳ 11/09/2026", or a range of two such dates. */
export function dateRange(from: string, to: string): string {
  const one = (iso: string) => {
    const [y, m, d] = iso.split('-').map(Number);
    return `${DAY_LETTERS[new Date(y, m - 1, d).getDay()]} ${String(d).padStart(2, '0')}/${String(m).padStart(2, '0')}/${y}`;
  };
  return from === to ? one(from) : `${one(from)} – ${one(to)}`;
}

/**
 * The holiday calendar of the chosen year: holidays, camp days and special days. A
 * general calendar, and a kindergarten can have its own. When the manager approves it,
 * it is emailed to the parents as a designed PDF; WhatsApp links are there too.
 */
import { Collapsible } from '../../shared/collapsible';

@Component({
  selector: 'app-calendar-card',
  imports: [DatePipe, Collapsible],
  templateUrl: './calendar-card.html',
})
export class CalendarCard {
  private readonly api = inject(ApiService);
  readonly yearId = input.required<number>();
  readonly yearName = input<string>('');
  /** Null = the general calendar. */
  readonly kindergartenId = input<number | null>(null);
  readonly kindergartenName = input<string>('');

  protected readonly kinds = Object.entries(CALENDAR_KIND_TEXT) as [CalendarEventKind, string][];
  protected readonly kindText = CALENDAR_KIND_TEXT;
  protected readonly dateRange = dateRange;
  protected readonly calendar = signal<CalendarInfo | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);

  /** In a kindergarten that uses the general calendar, it is shown but changed only in the general settings. */
  protected readonly editable = computed(() => this.kindergartenId() === null || !!this.calendar()?.isOwn);

  // The form for adding or changing a day
  protected readonly editingId = signal<number | 'new' | null>(null);
  protected readonly draft = signal<SaveCalendarEventRequest>(this.empty());

  // Approving and sending
  protected readonly confirmApprove = signal(false);
  protected readonly confirmBackToGeneral = signal(false);
  protected readonly result = signal<string | null>(null);
  protected readonly recipients = signal<CalendarRecipients | null>(null);

  constructor() {
    effect(() => {
      const yearId = this.yearId();
      const k = this.kindergartenId();
      this.reset();
      this.api.getCalendar(yearId, k).subscribe((c) => this.calendar.set(c));
    });
  }

  private reset(): void {
    this.calendar.set(null);
    this.editingId.set(null);
    this.error.set(null);
    this.result.set(null);
    this.recipients.set(null);
    this.confirmApprove.set(false);
    this.confirmBackToGeneral.set(false);
  }

  private empty(): SaveCalendarEventRequest {
    return { kind: 'Holiday', title: '', fromDate: '', toDate: null, notes: null };
  }

  protected pdfUrl(): string {
    return this.api.calendarPdfUrl(this.yearId(), this.kindergartenId());
  }

  protected add(): void {
    this.draft.set(this.empty());
    this.editingId.set('new');
    this.error.set(null);
  }

  protected edit(e: CalendarEventInfo): void {
    this.draft.set({ kind: e.kind, title: e.title, fromDate: e.fromDate, toDate: e.toDate === e.fromDate ? null : e.toDate, notes: e.notes });
    this.editingId.set(e.id);
    this.error.set(null);
  }

  protected set(field: keyof SaveCalendarEventRequest, value: string): void {
    this.draft.update((d) => ({ ...d, [field]: value === '' && field !== 'title' && field !== 'fromDate' ? null : value }));
  }

  protected saveEvent(): void {
    const d = this.draft();
    if (!d.title.trim() || !d.fromDate) {
      this.error.set('כותבים שם ותאריך.');
      return;
    }
    const id = this.editingId();
    const request$ = id === 'new'
      ? this.api.addCalendarEvent(this.yearId(), this.kindergartenId(), d)
      : this.api.updateCalendarEvent(id as number, d);
    this.run(request$, () => this.editingId.set(null));
  }

  protected remove(e: CalendarEventInfo): void {
    this.run(this.api.deleteCalendarEvent(e.id));
  }

  protected makeOwn(): void {
    this.run(this.api.makeOwnCalendar(this.yearId(), this.kindergartenId()!));
  }

  protected backToGeneral(): void {
    this.run(this.api.deleteOwnCalendar(this.yearId(), this.kindergartenId()!), () => this.confirmBackToGeneral.set(false));
  }

  protected approve(): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.approveCalendar(this.yearId(), this.kindergartenId()).subscribe({
      next: (r) => {
        this.busy.set(false);
        this.confirmApprove.set(false);
        this.calendar.set(r.calendar);
        this.result.set(`הלוח אושר ונשלח ב-${r.emailsSent} מיילים.`
          + (r.familiesWithoutEmail > 0 ? ` ל-${r.familiesWithoutEmail} משפחות אין מייל: אפשר לשלוח להן בוואטסאפ, למטה.` : ''));
        this.showRecipients();
      },
      error: (e: HttpErrorResponse) => this.fail(e),
    });
  }

  protected showRecipients(): void {
    this.api.getCalendarRecipients(this.yearId(), this.kindergartenId()).subscribe({
      next: (r) => this.recipients.set(r),
      error: (e: HttpErrorResponse) => this.fail(e),
    });
  }

  private run(request$: ReturnType<ApiService['getCalendar']>, then?: () => void): void {
    this.busy.set(true);
    this.error.set(null);
    request$.subscribe({
      next: (c) => {
        this.busy.set(false);
        this.calendar.set(c);
        this.recipients.set(null);
        then?.();
      },
      error: (e: HttpErrorResponse) => this.fail(e),
    });
  }

  private fail(e: HttpErrorResponse): void {
    this.busy.set(false);
    const errors = e.error?.errors as Record<string, string[]> | undefined;
    this.error.set(errors ? Object.values(errors)[0][0] : errorMessage(e, 'הפעולה נכשלה.'));
  }
}
