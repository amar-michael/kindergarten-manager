import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, computed, effect, inject, input, numberAttribute, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { FORM_STATE_TEXT, FormDetails, FormInfo, SendFormResult } from '../../core/api.models';
import { ApiService } from '../../core/api.service';
import { ThemeService } from '../../core/theme.service';
import { DetailsEditor } from '../../shared/details-editor';
import { FormText } from '../../shared/form-text';
import { errorMessage } from '../../shared/late-pickup';

/**
 * A registration form, for the manager: send it to the parents, upload a signed copy,
 * check the details the parents filled in and approve them, and see (and print) what
 * was signed. Opened by the form's id, or by a child's registration (which may not have
 * a form yet: then it can be sent from here).
 */
@Component({
  selector: 'app-registration-form',
  imports: [RouterLink, DatePipe, NgTemplateOutlet, FormsModule, FormText, DetailsEditor],
  templateUrl: './registration-form.html',
})
export class RegistrationFormPage {
  private readonly api = inject(ApiService);

  protected pdfUrl(formId: number, current: boolean): string {
    return this.api.formPdfUrl(formId, current);
  }
  readonly formId = input(undefined, { transform: (v: unknown) => (v == null ? undefined : numberAttribute(v)) });
  readonly registrationId = input(undefined, { transform: (v: unknown) => (v == null ? undefined : numberAttribute(v)) });

  protected readonly form = signal<FormInfo | null>(null);
  /** Opened by a registration that has no form yet. */
  protected readonly noForm = signal(false);
  protected readonly sent = signal<SendFormResult | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly copied = signal(false);
  protected readonly stateText = FORM_STATE_TEXT;
  /** Another address to send to; empty = the parents' email. */
  protected otherEmail = '';

  /** The details being checked before approving. */
  protected readonly review = signal<FormDetails | null>(null);
  protected readonly startDate = signal('');
  protected readonly applied = signal(false);
  /** The personal terms being written. */
  protected terms = '';
  private readonly router = inject(Router);

  protected readonly isInquiry = computed(() => !!this.form()?.inquiryId && !this.form()?.registrationId);

  private readonly theme = inject(ThemeService);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.theme.reset());
    effect(() => {
      const formId = this.formId();
      const registrationId = this.registrationId();
      if (formId) {
        this.load(this.api.getForm(formId));
      } else if (registrationId) {
        this.load(this.api.getRegistrationForm(registrationId), true);
      }
    });
  }

  private load(call: Observable<FormInfo>, missingIsOk = false): void {
    call.subscribe({
      next: (form) => this.show(form),
      error: (e: HttpErrorResponse) => {
        if (missingIsOk && e.status === 404) {
          this.noForm.set(true);
        } else {
          this.error.set(errorMessage(e, 'הטופס לא נמצא.'));
        }
      },
    });
  }

  private show(form: FormInfo): void {
    this.form.set(form);
    this.noForm.set(false);
    this.review.set(form.details);
    this.terms = form.personalTerms ?? '';
    this.startDate.set(form.desiredStartDate ?? form.yearFirstDay);
    this.theme.useKindergartenColor(form.kindergartenColor);
  }

  protected send(): void {
    const form = this.form();
    const registrationId = this.registrationId();
    const call = form
      ? this.api.resendForm(form.id, this.otherEmail.trim() || undefined)
      : registrationId
        ? this.api.sendRegistrationForm(registrationId, this.otherEmail.trim() || undefined)
        : null;
    if (!call) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    this.copied.set(false);
    call.subscribe({
      next: (result) => {
        this.busy.set(false);
        this.sent.set(result);
        this.show(result.form);
      },
      error: (e: HttpErrorResponse) => {
        this.busy.set(false);
        this.error.set(errorMessage(e, 'השליחה נכשלה.'));
      },
    });
  }

  protected async copyLink(link: string): Promise<void> {
    await navigator.clipboard.writeText(link);
    this.copied.set(true);
  }

  protected upload(input: HTMLInputElement): void {
    const file = input.files?.[0];
    const form = this.form();
    if (!file || !form) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    this.api.uploadSignedForm(form.id, file).subscribe({
      next: (updated) => {
        this.busy.set(false);
        input.value = '';
        this.show(updated);
        // A paper form: the manager types the details from it, starting from what is known.
        if (!updated.details && !updated.detailsAppliedAt) {
          this.startReview(updated);
        }
      },
      error: (e: HttpErrorResponse) => {
        this.busy.set(false);
        input.value = '';
        this.error.set(errorMessage(e, 'ההעלאה נכשלה.'));
      },
    });
  }

  /** Details to check when the parents did not fill them in (a paper form). */
  protected startReview(form: FormInfo): void {
    this.review.set(
      form.current ?? {
        child: { firstName: '', lastName: '', nationalId: null, birthDate: null, notes: null },
        parents: [{ firstName: form.name.split(' ')[0] ?? '', lastName: form.name.split(' ').slice(1).join(' '), nationalId: null, phone: null, email: form.suggestedEmail }],
      },
    );
  }

  protected apply(): void {
    const form = this.form();
    const details = this.review();
    if (!form || !details) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    this.api.applyFormDetails(form.id, details, this.isInquiry() ? this.startDate() : undefined).subscribe({
      next: (updated) => {
        this.busy.set(false);
        this.applied.set(true);
        this.show(updated);
      },
      error: (e: HttpErrorResponse) => {
        this.busy.set(false);
        this.error.set(errorMessage(e, 'הקליטה נכשלה.'));
      },
    });
  }

  /** An unsigned form is filled again with what is up to date. */
  protected refresh(): void {
    this.act(this.api.refreshForm(this.form()!.id), 'העדכון נכשל.');
  }

  /** Personal terms on an unsigned form: saved, and the text is filled again. */
  protected saveTerms(): void {
    this.act(this.api.setPersonalTerms(this.form()!.id, this.terms), 'השמירה נכשלה.');
  }

  /** A signed form changed: a corrected one is sent to the parents to sign again. */
  protected amend(): void {
    const form = this.form()!;
    this.busy.set(true);
    this.error.set(null);
    const terms = this.terms.trim() === (form.personalTerms ?? '') ? null : this.terms;
    this.api.amendForm(form.id, terms, this.otherEmail.trim() || undefined).subscribe({
      next: (result) => {
        this.busy.set(false);
        this.sent.set(result);
        this.router.navigate(['/forms', result.form.id]);
      },
      error: (e: HttpErrorResponse) => {
        this.busy.set(false);
        this.error.set(errorMessage(e, 'השליחה נכשלה.'));
      },
    });
  }

  private act(call: Observable<FormInfo>, failure: string): void {
    this.busy.set(true);
    this.error.set(null);
    call.subscribe({
      next: (form) => {
        this.busy.set(false);
        this.show(form);
      },
      error: (e: HttpErrorResponse) => {
        this.busy.set(false);
        this.error.set(errorMessage(e, failure));
      },
    });
  }

  protected fileUrl(): string {
    return this.api.signedFormFileUrl(this.form()!.id);
  }

  protected print(): void {
    window.print();
  }
}
