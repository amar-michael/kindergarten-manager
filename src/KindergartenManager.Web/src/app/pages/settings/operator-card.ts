import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { OperatorInfo } from '../../core/api.models';
import { ApiService } from '../../core/api.service';
import { errorMessage } from '../../shared/late-pickup';
import { SignaturePad } from '../../shared/signature-pad';

/**
 * The operator of all the kindergartens: name, ID number and signature. They go into
 * every contract; a signed contract keeps a copy, so a new signature does not change it.
 */
import { Collapsible } from '../../shared/collapsible';

@Component({
  selector: 'app-operator-card',
  imports: [SignaturePad, DatePipe, Collapsible],
  template: `
    <div class="card card-ornate gan-accent shadow-sm mt-4" collapsible="settings-operator">
      <div class="card-header">המפעילה: פרטים וחתימה לחוזים</div>
      <div class="card-body">
        <p class="text-muted small">הפרטים והחתימה נכנסים לכל טופס רישום, בכל הגנים. גן עם מפעילה אחרת: כותבים את שמה בהגדרות של אותו גן.</p>
        <div class="row g-3">
          <div class="col-md-6">
            <label class="form-label" for="operatorName">שם המפעילה</label>
            <input class="form-control" id="operatorName" maxlength="100" [value]="name()" (input)="name.set($any($event.target).value); saved.set(false)">
          </div>
          <div class="col-md-6">
            <label class="form-label" for="operatorId">מספר זהות</label>
            <input class="form-control ltr" id="operatorId" inputmode="numeric" maxlength="9" [value]="nationalId()" (input)="nationalId.set($any($event.target).value); saved.set(false)">
          </div>
          <div class="col-12">
            <div class="form-label">חתימה</div>
            @if (signing()) {
              <div style="max-width: 460px"><app-signature-pad (changed)="newSignature.set($event); saved.set(false)" /></div>
              @if (current()?.signature) {
                <button type="button" class="btn btn-sm btn-link px-0" (click)="signing.set(false); newSignature.set(null)">ביטול, להשאיר את החתימה הקיימת</button>
              }
            } @else if (current()?.signature; as sig) {
              <div class="d-flex flex-wrap align-items-end gap-3">
                <img [src]="sig" alt="החתימה השמורה" class="border rounded bg-white p-1" style="max-height: 90px; max-width: 300px">
                <div class="small text-muted">נשמרה ב-{{ current()!.signatureUpdatedAt | date: 'dd/MM/yyyy' }}</div>
                <button type="button" class="btn btn-sm btn-outline-secondary" (click)="signing.set(true)">חתימה חדשה</button>
              </div>
            }
          </div>
        </div>
        @if (error(); as e) { <div class="alert alert-danger mt-3 mb-0">{{ e }}</div> }
        <div class="d-flex align-items-center gap-2 mt-3">
          <button type="button" class="btn btn-primary" (click)="save()" [disabled]="busy()">שמירה</button>
          @if (saved()) { <span class="text-success small">✓ נשמר</span> }
        </div>
      </div>
    </div>
  `,
})
export class OperatorCard {
  private readonly api = inject(ApiService);
  protected readonly current = signal<OperatorInfo | null>(null);
  protected readonly name = signal('');
  protected readonly nationalId = signal('');
  protected readonly newSignature = signal<string | null>(null);
  protected readonly signing = signal(false);
  protected readonly busy = signal(false);
  protected readonly saved = signal(false);
  protected readonly error = signal<string | null>(null);

  constructor() {
    this.api.getOperator().subscribe((o) => this.show(o));
  }

  private show(o: OperatorInfo): void {
    this.current.set(o);
    this.name.set(o.name ?? '');
    this.nationalId.set(o.nationalId ?? '');
    this.signing.set(!o.signature);
    this.newSignature.set(null);
  }

  protected save(): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.saveOperator({
      name: this.name().trim() || null,
      nationalId: this.nationalId().trim() || null,
      signature: this.newSignature(),
    }).subscribe({
      next: (o) => {
        this.show(o);
        this.busy.set(false);
        this.saved.set(true);
      },
      error: (e: HttpErrorResponse) => {
        this.busy.set(false);
        const errors = e.error?.errors as Record<string, string[]> | undefined;
        this.error.set(errors ? Object.values(errors)[0][0] : errorMessage(e, 'השמירה נכשלה.'));
      },
    });
  }
}
