import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MonthStaffInfo, StaffContactInfo } from '../core/api.models';
import { ApiService } from '../core/api.service';

const MONTHS = ['ינואר', 'פברואר', 'מרץ', 'אפריל', 'מאי', 'יוני', 'יולי', 'אוגוסט', 'ספטמבר', 'אוקטובר', 'נובמבר', 'דצמבר'];

/**
 * The staff of a kindergarten with their contact details, and a counter for the month shown:
 * the most children on the same day (by their start and end dates), the staff they need by the
 * ratio (6 children for each), and the staff needed after closing for the children staying late.
 */
import { Collapsible } from './collapsible';

@Component({
  selector: 'app-month-staff',
  imports: [FormsModule, RouterLink, Collapsible],
  template: `
    @if (info(); as s) {
      <div class="card card-ornate gan-accent shadow-sm mb-4" collapsible="gan-staff">
        <div class="card-header d-flex flex-wrap align-items-center gap-2 staff-header">
          <svg class="staff-icon" viewBox="0 0 24 24" width="20" height="20" aria-hidden="true">
            <circle cx="9" cy="8" r="3.2" fill="none" stroke="currentColor" stroke-width="1.7"/>
            <path d="M3 19c0-3.3 2.7-5.5 6-5.5s6 2.2 6 5.5" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round"/>
            <circle cx="17" cy="9" r="2.5" fill="none" stroke="currentColor" stroke-width="1.5"/>
            <path d="M16 13.6c2.9 0 5 1.8 5 4.6" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round"/>
          </svg>
          <span class="fw-semibold">צוות הגן ומספר הילדים</span>
          <span class="month-pill">{{ monthName() }}</span>
          <a class="btn btn-edit ms-auto"
             routerLink="/settings" [queryParams]="{ ganId: kindergartenId(), schoolYear: schoolYearId(), section: 'staff' }">
            <svg viewBox="0 0 16 16" width="13" height="13" aria-hidden="true"><path d="M2 12.5V14h1.5l8.2-8.2-1.5-1.5L2 12.5zm11.7-7.4a.9.9 0 000-1.3l-1-1a.9.9 0 00-1.3 0l-.9.9 1.5 1.5.7-.1z" fill="currentColor"/></svg> עריכת שיבוץ הצוות
          </a>
        </div>
        <div class="card-body">
          <!-- The counter -->
          <div class="row g-3 mb-4 text-center">
            <div class="col-6 col-lg-3">
              <div class="counter">
                <div class="counter-value">{{ s.children }}</div>
                <div class="counter-label">הכי הרבה ילדים ביום אחד החודש</div>
              </div>
            </div>
            <div class="col-6 col-lg-3">
              <div class="counter">
                <div class="counter-value">{{ s.staffNeeded }}</div>
                <div class="counter-label">אנשי צוות נדרשים{{ s.openTime ? ' (' + s.openTime + '–' + s.closeTime + ')' : '' }}</div>
              </div>
            </div>
            <div class="col-6 col-lg-3">
              <div class="counter">
                <div class="counter-value">{{ positionsText(s.positions) }}</div>
                <div class="counter-label">משרות משובצות</div>
              </div>
            </div>
            <div class="col-6 col-lg-3">
              <div class="counter" [class.counter-bad]="s.missing > 0" [class.counter-good]="s.missing === 0">
                @if (s.missing > 0) {
                  <div class="counter-value">חסר {{ positionsText(s.missing) }}</div>
                  <div class="counter-label">{{ s.missing < 1 ? 'אפשר לחפש מישהי בחלקיות משרה' : 'משרות לגיוס' }}</div>
                } @else {
                  <div class="counter-value">✓</div>
                  <div class="counter-label">יש מספיק צוות{{ spare() > 0 ? ' · עוד ' + spare() + ' מקומות פנויים' : '' }}</div>
                }
              </div>
            </div>
          </div>

          @if (s.late.length) {
            <div class="mb-4">
              <div class="small text-body-secondary mb-2">אחרי שעת הסגירה (יציאה מאוחרת):</div>
              <div class="d-flex flex-wrap gap-2">
                @for (l of s.late; track l.until) {
                  <span class="late-chip">
                    עד {{ l.until }}: <strong>{{ l.children }}</strong> ילדים ←
                    <strong>{{ l.staffNeeded }}</strong> {{ l.staffNeeded === 1 ? 'אשת צוות' : 'נשות צוות' }}
                  </span>
                }
              </div>
            </div>
          }

          <!-- The staff -->
          @if (s.members.length) {
            <div class="table-responsive">
              <table class="table table-sm align-middle mb-0">
                <thead><tr><th>שם</th><th>משרה</th><th>טלפון</th><th>מייל</th><th></th></tr></thead>
                <tbody>
                  @for (m of s.members; track m.employeeId ?? 0) {
                    <tr>
                      <td>
                        {{ m.name }}
                        @if (m.isOperator) { <span class="badge text-bg-light border ms-1">מפעילה</span> }
                        @if (m.otherKindergartens.length) {
                          <div class="small text-body-secondary">גם ב{{ m.otherKindergartens.join(', ') }}</div>
                        }
                      </td>
                      <td>{{ shareText(m.share) }}</td>
                      @if (editing() === key(m)) {
                        <td><input class="form-control form-control-sm" dir="ltr" type="tel" [(ngModel)]="phone" aria-label="טלפון"></td>
                        <td><input class="form-control form-control-sm" dir="ltr" type="email" [(ngModel)]="email" aria-label="מייל"></td>
                        <td class="text-nowrap">
                          <button type="button" class="btn btn-sm btn-primary" (click)="save(m)" [disabled]="saving()">שמירה</button>
                          <button type="button" class="btn btn-sm btn-link" (click)="editing.set(null)">ביטול</button>
                        </td>
                      } @else {
                        <td>
                          @if (m.phone) { <a dir="ltr" [href]="'tel:' + m.phone">{{ m.phone }}</a> } @else { <span class="text-body-secondary">—</span> }
                        </td>
                        <td>
                          @if (m.email) { <a dir="ltr" [href]="'mailto:' + m.email">{{ m.email }}</a> } @else { <span class="text-body-secondary">—</span> }
                        </td>
                        <td class="text-nowrap">
                          @if (m.whatsAppLink) {
                            <a class="btn btn-sm btn-outline-success" [href]="m.whatsAppLink" target="_blank" rel="noopener">וואטסאפ</a>
                          }
                          <button type="button" class="btn btn-edit btn-edit-sm" (click)="edit(m)"><svg viewBox="0 0 16 16" width="13" height="13" aria-hidden="true"><path d="M2 12.5V14h1.5l8.2-8.2-1.5-1.5L2 12.5zm11.7-7.4a.9.9 0 000-1.3l-1-1a.9.9 0 00-1.3 0l-.9.9 1.5 1.5.7-.1z" fill="currentColor"/></svg> עריכת פרטים</button>
                        </td>
                      }
                    </tr>
                  }
                </tbody>
              </table>
            </div>
            @if (error()) { <div class="alert alert-danger py-2 mt-2 mb-0">{{ error() }}</div> }
          } @else {
            <p class="text-body-secondary mb-0">עוד לא שובץ צוות לגן בשנה הזו. משבצים בדף ההגדרות, בכרטיס "צוות הגן".</p>
          }
        </div>
      </div>
    }
  `,
  styles: `
    .staff-header { padding-left: 3rem; }
    .staff-icon { color: var(--theme-600, #a8873a); }
    .month-pill { font-size: 0.78rem; padding: 0.1rem 0.6rem; border-radius: 1rem; background: var(--theme-100, #f6edd5); color: var(--theme-700, #6b5620); }
    .counter { border: 1px solid var(--theme-200, #eadfc4); border-radius: 0.6rem; padding: 0.7rem 0.4rem; background: var(--theme-50, #fbf8f0); height: 100%; }
    .counter-value { font-size: 1.6rem; font-weight: 700; color: var(--theme-700, #6b5620); line-height: 1.2; }
    .counter-label { font-size: 0.8rem; color: #666; }
    .counter-bad { background: #fbe9e7; border-color: #f2c6c2; }
    .counter-bad .counter-value { color: #a33a2e; font-size: 1.3rem; }
    .counter-good { background: #eaf5ea; border-color: #cfe7cf; }
    .counter-good .counter-value { color: #2e7a3a; }
    .late-chip { border: 1px solid #f5e1a4; background: #fdf6df; border-radius: 1rem; padding: 0.2rem 0.75rem; font-size: 0.9rem; }
  `,
})
export class MonthStaff {
  private readonly api = inject(ApiService);
  readonly kindergartenId = input.required<number>();
  readonly schoolYearId = input.required<number>();
  /** The month shown: yyyy-mm-01. */
  readonly month = input.required<string>();

  protected readonly info = signal<MonthStaffInfo | null>(null);
  protected readonly editing = signal<string | null>(null);
  protected readonly saving = signal(false);
  protected readonly error = signal('');
  protected phone = '';
  protected email = '';

  constructor() {
    effect(() => this.load(this.schoolYearId(), this.kindergartenId(), this.month()));
  }

  private load(year: number, k: number, month: string): void {
    this.api.getMonthStaff(year, k, month).subscribe({ next: (i) => this.info.set(i), error: () => this.info.set(null) });
  }

  protected readonly monthName = computed(() => {
    const [y, m] = this.month().split('-').map(Number);
    return `${MONTHS[m - 1]} ${y}`;
  });

  /** Places still free with the staff placed: whole positions x 6, up to the maximum. */
  protected readonly spare = computed(() => {
    const s = this.info();
    if (!s) return 0;
    let places = Math.floor(s.positions + 1e-9) * s.childrenPerStaff;
    if (s.maximum > 0) places = Math.min(places, s.maximum);
    return Math.max(0, places - s.children);
  });

  protected key(m: StaffContactInfo): string {
    return m.isOperator ? 'op' : `e${m.employeeId}`;
  }

  protected shareText(share: number): string {
    return share >= 1 ? 'מלאה' : share === 0.5 ? 'חצי' : `${Math.round(share * 100)}%`;
  }

  protected positionsText(n: number): string {
    if (n === 0.5) return 'חצי משרה';
    if (Number.isInteger(n)) return n === 1 ? 'משרה אחת' : `${n} משרות`;
    return `${n} משרות`;
  }

  protected edit(m: StaffContactInfo): void {
    this.phone = m.phone ?? '';
    this.email = m.email ?? '';
    this.error.set('');
    this.editing.set(this.key(m));
  }

  protected save(m: StaffContactInfo): void {
    this.saving.set(true);
    this.api.saveStaffContact(m.isOperator ? null : m.employeeId, this.phone, this.email).subscribe({
      next: () => {
        this.saving.set(false);
        this.editing.set(null);
        this.load(this.schoolYearId(), this.kindergartenId(), this.month());
      },
      error: () => {
        this.saving.set(false);
        this.error.set('לא הצלחנו לשמור. בדקי שכתובת המייל תקינה.');
      },
    });
  }
}
