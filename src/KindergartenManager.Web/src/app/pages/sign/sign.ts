import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { FormDetails, PublicFormInfo } from '../../core/api.models';
import { ApiService } from '../../core/api.service';
import { ThemeService } from '../../core/theme.service';
import { DetailsEditor } from '../../shared/details-editor';
import { FormText } from '../../shared/form-text';
import { SignaturePad } from '../../shared/signature-pad';
import { errorMessage } from '../../shared/late-pickup';

/**
 * The page parents open from the email, in two steps: they fill in the child's and the
 * parents' details, then read the form filled with them and sign. No login: the
 * personal code in the link is the only key. The page shows only this form, without
 * the menu of the system.
 */
@Component({
  selector: 'app-sign',
  imports: [FormsModule, DatePipe, FormText, SignaturePad, DetailsEditor],
  templateUrl: './sign.html',
})
export class SignPage {
  private readonly api = inject(ApiService);
  readonly token = input.required<string>();

  protected readonly form = signal<PublicFormInfo | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly fieldErrors = signal<Record<string, string[]>>({});
  protected readonly saving = signal(false);

  protected signerName = '';
  protected signerNationalId = '';
  protected agree = false;
  protected readonly signature = signal<string | null>(null);

  /** Step 1: the details being filled in. */
  protected readonly details = signal<FormDetails | null>(null);
  /** The parents went back from the form to correct the details. */
  protected readonly editing = signal(false);

  constructor() {
    const theme = inject(ThemeService);
    inject(DestroyRef).onDestroy(() => theme.reset());
    effect(() => {
      this.api.getPublicForm(this.token()).subscribe({
        next: (form) => {
          this.form.set(form);
          this.details.set(form.details);
          theme.useKindergartenColor(form.kindergartenColor);
        },
        error: (e: HttpErrorResponse) =>
          this.loadError.set(e.status === 429 ? 'יותר מדי ניסיונות. נסו שוב בעוד דקה.' : errorMessage(e, 'הקישור לא תקין או שפג תוקפו.')),
      });
    });
  }

  protected fieldError(name: string): string | undefined {
    return this.fieldErrors()[name]?.[0];
  }

  /** Step 1 done: the server checks the details and fills the form with them. */
  protected submitDetails(): void {
    const details = this.details();
    if (!details) {
      return;
    }
    this.saving.set(true);
    this.error.set(null);
    this.fieldErrors.set({});
    this.api.submitPublicDetails(this.token(), details).subscribe({
      next: (form) => {
        this.saving.set(false);
        this.form.set(form);
        this.editing.set(false);
        window.scrollTo({ top: 0, behavior: 'smooth' });
      },
      error: (e: HttpErrorResponse) => {
        this.saving.set(false);
        const errors = (e.error?.errors ?? {}) as Record<string, string[]>;
        this.fieldErrors.set(errors);
        this.error.set(Object.keys(errors).length ? 'יש לתקן את השדות המסומנים.' : errorMessage(e, 'הפרטים לא נשמרו. נסו שוב.'));
      },
    });
  }

  protected sign(): void {
    this.error.set(null);
    this.fieldErrors.set({});
    const signature = this.signature();
    if (!this.signerName.trim() || !this.signerNationalId.trim() || !signature || !this.agree) {
      this.error.set('יש למלא שם ומספר זהות, לחתום במסגרת ולאשר את ההסכמה.');
      return;
    }

    this.saving.set(true);
    this.api
      .signPublicForm(this.token(), {
        signerName: this.signerName, signerNationalId: this.signerNationalId, agree: this.agree, signature,
        contentHash: this.form()?.contentHash ?? null,
      })
      .subscribe({
        next: (form) => {
          this.saving.set(false);
          this.form.set(form);
          window.scrollTo({ top: 0, behavior: 'smooth' });
        },
        error: (e: HttpErrorResponse) => {
          this.saving.set(false);
          if (e.status === 409 && e.error?.form) {
            // The form was updated while the page was open: show the new text to read again.
            this.form.set(e.error.form);
            this.agree = false;
            this.error.set(e.error.detail);
            window.scrollTo({ top: 0, behavior: 'smooth' });
            return;
          }
          const errors = (e.error?.errors ?? {}) as Record<string, string[]>;
          // The server names the fields in PascalCase; the page in camelCase.
          this.fieldErrors.set(Object.fromEntries(Object.entries(errors).map(([k, v]) => [k[0].toLowerCase() + k.slice(1), v])));
          this.error.set(Object.keys(errors).length ? 'יש לתקן את השדות המסומנים.' : errorMessage(e, 'החתימה לא נשמרה. נסו שוב.'));
        },
      });
  }
}
