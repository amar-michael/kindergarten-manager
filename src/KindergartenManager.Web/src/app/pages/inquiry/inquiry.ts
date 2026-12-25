import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, effect, inject, input, numberAttribute, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import {
  FORM_STATE_TEXT, INQUIRY_STATUS_TEXT, InquiryInfo, REGISTRATION_STATUS_TEXT, SaveInquiryRequest, SendFormResult,
} from '../../core/api.models';
import { ApiService } from '../../core/api.service';
import { errorMessage } from '../../shared/late-pickup';
import { InquiryFields } from './inquiry-fields';

/** One inquiry and its stages: details, visit, registration form, and the child once registered. */
@Component({
  selector: 'app-inquiry',
  imports: [RouterLink, DatePipe, FormsModule, InquiryFields],
  templateUrl: './inquiry.html',
})
export class InquiryPage {
  private readonly api = inject(ApiService);
  readonly inquiryId = input.required({ transform: numberAttribute });

  protected readonly inquiry = signal<InquiryInfo | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly statusText = INQUIRY_STATUS_TEXT;
  protected readonly formText = FORM_STATE_TEXT;
  protected readonly registrationText = REGISTRATION_STATUS_TEXT;

  protected readonly editing = signal(false);
  protected readonly draft = signal<SaveInquiryRequest | null>(null);
  protected readonly fieldErrors = signal<Record<string, string[]>>({});

  /** The visit time being chosen, "yyyy-MM-ddTHH:mm". */
  protected visitAt = '';
  protected readonly sent = signal<SendFormResult | null>(null);

  /** The stages shown on top, in order. */
  protected readonly steps = [
    { key: 'details', text: 'פנייה' },
    { key: 'visit', text: 'ביקור' },
    { key: 'form', text: 'טופס רישום' },
    { key: 'review', text: 'בדיקה וקליטה' },
  ];

  constructor() {
    effect(() => this.run(this.api.getInquiry(this.inquiryId())));
  }

  /** How far the inquiry got: 0 = only the details, 4 = the child was registered. */
  protected reached(i: InquiryInfo): number {
    if (i.status === 'Converted') return 4;
    if (i.formState === 'Signed' || i.formState === 'Filled') return 3;
    if (i.formState === 'Sent') return 2;
    if (i.status === 'Visited' || i.status === 'VisitScheduled') return i.status === 'Visited' ? 2 : 1;
    return 0;
  }

  protected visitPassed(i: InquiryInfo): boolean {
    return i.status === 'Visited' || (!!i.visitAt && new Date(i.visitAt) < new Date());
  }

  private run(call: Observable<InquiryInfo>, after?: () => void): void {
    this.busy.set(true);
    this.error.set(null);
    call.subscribe({
      next: (i) => {
        this.busy.set(false);
        this.inquiry.set(i);
        if (i.visitAt && !this.visitAt) {
          this.visitAt = i.visitAt.slice(0, 16);
        }
        after?.();
      },
      error: (e: HttpErrorResponse) => {
        this.busy.set(false);
        const errors = e.error?.errors as Record<string, string[]> | undefined;
        if (errors && this.editing()) {
          this.fieldErrors.set(errors);
        } else {
          this.error.set(errorMessage(e, 'הפעולה נכשלה.'));
        }
      },
    });
  }

  protected startEditing(i: InquiryInfo): void {
    this.draft.set({
      kindergartenId: i.kindergartenId, schoolYearId: i.schoolYearId, parentName: i.parentName, phone: i.phone,
      email: i.email, childName: i.childName, childBirthDate: i.childBirthDate, desiredStartDate: i.desiredStartDate,
      source: i.source, notes: i.notes,
    });
    this.fieldErrors.set({});
    this.editing.set(true);
  }

  protected saveDetails(): void {
    this.fieldErrors.set({});
    this.run(this.api.updateInquiry(this.inquiryId(), this.draft()!), () => this.editing.set(false));
  }

  protected scheduleVisit(): void {
    if (this.visitAt) {
      this.run(this.api.scheduleVisit(this.inquiryId(), this.visitAt));
    }
  }

  protected visited(): void {
    this.run(this.api.markVisited(this.inquiryId()));
  }

  protected notRelevant(): void {
    this.run(this.api.markNotRelevant(this.inquiryId()));
  }

  protected reopen(): void {
    this.run(this.api.reopenInquiry(this.inquiryId()));
  }

  protected sendForm(): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.sendInquiryForm(this.inquiryId()).subscribe({
      next: (result) => {
        this.sent.set(result);
        this.run(this.api.getInquiry(this.inquiryId()));
      },
      error: (e: HttpErrorResponse) => {
        this.busy.set(false);
        this.error.set(errorMessage(e, 'השליחה נכשלה.'));
      },
    });
  }

  protected async copy(link: string): Promise<void> {
    await navigator.clipboard.writeText(link);
  }
}
