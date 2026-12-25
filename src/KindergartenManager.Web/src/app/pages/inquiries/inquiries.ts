import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { INQUIRY_STATUS_TEXT, InquiryInfo, InquiryStatus } from '../../core/api.models';
import { ApiService } from '../../core/api.service';
import { KindergartenStore } from '../../core/kindergarten-store';
import { errorMessage } from '../../shared/late-pickup';
import { InquiryFields, emptyInquiry } from '../inquiry/inquiry-fields';

/** Inquiries: parents interested in a kindergarten, from the first call until the child is registered. */
@Component({
  selector: 'app-inquiries',
  imports: [RouterLink, DatePipe, FormsModule, InquiryFields],
  templateUrl: './inquiries.html',
})
export class InquiriesPage {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  protected readonly store = inject(KindergartenStore);

  /** From the address: /inquiries?status=FormSent shows only the inquiries in that step. */
  readonly status = input<string>();
  protected readonly statusFilter = computed(() => {
    const s = this.status();
    return s && s in INQUIRY_STATUS_TEXT ? (s as InquiryStatus) : null;
  });

  protected readonly inquiries = signal<InquiryInfo[] | null>(null);
  /** The list shown: all, or only the step chosen. */
  protected readonly shown = computed(() => {
    const list = this.inquiries();
    const s = this.statusFilter();
    return list && s ? list.filter((i) => i.status === s) : list;
  });
  protected readonly includeClosed = signal(false);
  protected readonly statusText = INQUIRY_STATUS_TEXT;
  protected readonly error = signal<string | null>(null);

  /** The new-inquiry form, open or closed. */
  protected readonly adding = signal(false);
  protected readonly draft = signal(emptyInquiry());
  protected readonly fieldErrors = signal<Record<string, string[]>>({});
  protected readonly saving = signal(false);

  /** Visits from today on, nearest first. */
  protected readonly upcomingVisits = computed(() => {
    const now = new Date();
    now.setHours(0, 0, 0, 0);
    return (this.inquiries() ?? [])
      .filter((i) => i.status === 'VisitScheduled' && i.visitAt && new Date(i.visitAt) >= now)
      .sort((a, b) => a.visitAt!.localeCompare(b.visitAt!));
  });

  constructor() {
    // A closed step (registered, not relevant) is seen only with the closed inquiries.
    effect(() => {
      const s = this.statusFilter();
      untracked(() => {
        if (s === 'Converted' || s === 'NotRelevant') this.includeClosed.set(true);
        this.load();
      });
    });
  }

  protected load(): void {
    this.api.getInquiries(this.includeClosed()).subscribe({
      next: (list) => this.inquiries.set(list),
      error: (e: HttpErrorResponse) => this.error.set(errorMessage(e, 'הפניות לא נטענו.')),
    });
  }

  protected toggleClosed(value: boolean): void {
    this.includeClosed.set(value);
    this.load();
  }

  protected startAdding(): void {
    // The gan is chosen by the manager; no gan is chosen for her.
    const year = this.store.nextYear() ?? this.store.currentYear();
    this.draft.set({ ...emptyInquiry(), kindergartenId: 0, schoolYearId: year?.id ?? 0 });
    this.fieldErrors.set({});
    this.adding.set(true);
  }

  protected save(): void {
    this.saving.set(true);
    this.fieldErrors.set({});
    this.api.createInquiry(this.draft()).subscribe({
      next: (inquiry) => {
        this.saving.set(false);
        this.router.navigate(['/inquiries', inquiry.id]);
      },
      error: (e: HttpErrorResponse) => {
        this.saving.set(false);
        const errors = e.error?.errors as Record<string, string[]> | undefined;
        if (errors) {
          this.fieldErrors.set(errors);
        } else {
          this.error.set(errorMessage(e, 'הפנייה לא נשמרה.'));
        }
      },
    });
  }

  /** What is next for the inquiry, in a few words. */
  protected nextStep(i: InquiryInfo): string {
    if (i.formNeedsReview) {
      return 'לבדוק ולקלוט את הפרטים';
    }
    switch (i.status) {
      case 'New':
        return 'לקבוע ביקור';
      case 'VisitScheduled':
        return 'ביקור';
      case 'Visited':
        return 'לשלוח טופס רישום';
      case 'FormSent':
        return i.formState === 'Filled' ? 'ההורים מילאו, עוד לא חתמו' : 'ממתינים להורים';
      case 'FormReturned':
        return 'לקלוט את הפרטים';
      default:
        return '';
    }
  }
}
