import { HttpErrorResponse } from '@angular/common/http';
import { Component, effect, inject, input, signal } from '@angular/core';
import { StaffInfo } from '../../core/api.models';
import { ApiService } from '../../core/api.service';
import { errorMessage } from '../../shared/late-pickup';

/**
 * The staff of a kindergarten in the chosen year, with the share of a position of each.
 * By law each staff member may care for up to 6 children; the shares add up and only
 * whole positions count, so the number of children allowed comes from here.
 */
import { Collapsible } from '../../shared/collapsible';

@Component({
  selector: 'app-staff-card',
  imports: [Collapsible],
  template: `
    <div class="card card-ornate gan-accent shadow-sm h-100" collapsible="settings-staff">
      <div class="card-header">צוות הגן ומספר הילדים</div>
      <div class="card-body">
        @if (staff(); as s) {
          <div class="d-flex flex-wrap align-items-baseline gap-2 mb-2">
            <span class="fs-4 fw-semibold">{{ s.capacity }}</span>
            <span>ילדים לכל היותר</span>
          </div>
          <p class="small text-body-secondary mb-3">
            {{ s.positions }} משרות
            @if (s.positions !== s.staffCounted) { (נספרות רק משרות שלמות: {{ s.staffCounted }}) }
            · {{ s.childrenPerStaff }} ילדים × {{ s.staffCounted }} = {{ s.childrenPerStaff * s.staffCounted }}
            @if (s.maximum > 0) { · מקסימום בגן: {{ s.maximum }} }
            · רשומים עכשיו: {{ s.children }}
          </p>
          @if (s.staffNeeded > 0) {
            <div class="alert alert-warning py-2 small">ל-{{ s.children }} הילדים הרשומים חסרה {{ positionText(s.staffNeeded) }} (אפשר גם אשת צוות בחלק משרה).</div>
          }

          <ul class="list-group list-group-flush mb-2">
            @for (m of s.members; track m.id) {
              <li class="list-group-item px-0 d-flex flex-wrap align-items-center gap-2">
                <span>{{ m.name }}</span>
                @if (m.otherKindergartens.length) { <span class="small text-body-secondary">(גם ב{{ m.otherKindergartens.join(', ') }})</span> }
                <select class="form-select form-select-sm ms-auto w-auto" [attr.aria-label]="'חלק המשרה של ' + m.name"
                        [value]="m.share" (change)="setShare(m.id, $any($event.target).value)" [disabled]="busy()">
                  @for (o of shares; track o.value) { <option [value]="o.value" [selected]="o.value === m.share">{{ o.text }}</option> }
                </select>
                <button type="button" class="btn btn-sm btn-link text-danger p-0" (click)="remove(m.id)" [disabled]="busy()">הסרה</button>
              </li>
            } @empty {
              <li class="list-group-item px-0 text-body-secondary">אין צוות משובץ לשנה הזו, ולכן אין מקומות.</li>
            }
          </ul>

          @if (s.candidates.length) {
            <div class="input-group input-group-sm">
              <select class="form-select" #who aria-label="הוספת אשת צוות">
                @for (c of s.candidates; track $index) { <option [value]="c.employeeId ?? ''">{{ c.name }}</option> }
              </select>
              <select class="form-select" style="max-width: 9rem" #share aria-label="חלק המשרה">
                @for (o of shares; track o.value) { <option [value]="o.value">{{ o.text }}</option> }
              </select>
              <button type="button" class="btn btn-outline-primary" (click)="add(who.value, share.value)" [disabled]="busy()">הוספה לצוות</button>
            </div>
          }
          <div class="form-text">חלקי המשרות בגן מתחברים, ונספרות רק משרות שלמות: שתי חצאי משרה שמשלימות זו את זו = אשת צוות אחת (6 ילדים).</div>
          @if (error(); as e) { <div class="alert alert-danger mt-2 mb-0">{{ e }}</div> }
        }
      </div>
    </div>
  `,
})
export class StaffCard {
  private readonly api = inject(ApiService);
  readonly yearId = input.required<number>();
  readonly kindergartenId = input.required<number>();
  protected readonly staff = signal<StaffInfo | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  constructor() {
    effect(() => {
      const yearId = this.yearId(), k = this.kindergartenId();
      this.staff.set(null);
      this.api.getStaff(yearId, k).subscribe((s) => this.staff.set(s));
    });
  }

  protected readonly shares = [
    { value: 1, text: 'משרה מלאה' },
    { value: 0.75, text: '¾ משרה' },
    { value: 0.5, text: 'חצי משרה' },
    { value: 0.25, text: '¼ משרה' },
  ];

  /** 0.5 → "חצי משרה", 1.5 → "משרה וחצי". */
  protected positionText(p: number): string {
    const whole = Math.floor(p), part = Math.round((p - whole) * 100) / 100;
    const parts: Record<number, string> = { 0.25: 'רבע', 0.5: 'חצי', 0.75: '¾' };
    if (whole === 0) return `${parts[part] ?? p} משרה`;
    const w = whole === 1 ? 'משרה' : `${whole} משרות`;
    return part === 0 ? (whole === 1 ? 'משרה אחת' : w) : part === 0.5 ? `${w} וחצי` : `${w} ו${parts[part] ?? part} משרה`;
  }

  protected add(who: string, share: string): void {
    this.run(this.api.addStaff(this.yearId(), this.kindergartenId(), who === '' ? null : Number(who), Number(share)));
  }

  protected setShare(id: number, share: string): void {
    this.run(this.api.updateStaff(id, Number(share)));
  }

  protected remove(id: number): void {
    this.run(this.api.removeStaff(id));
  }

  private run(request$: ReturnType<ApiService['getStaff']>): void {
    this.busy.set(true);
    this.error.set(null);
    request$.subscribe({
      next: (s) => { this.staff.set(s); this.busy.set(false); },
      error: (e: HttpErrorResponse) => { this.busy.set(false); this.error.set(errorMessage(e, 'הפעולה נכשלה.')); },
    });
  }
}
