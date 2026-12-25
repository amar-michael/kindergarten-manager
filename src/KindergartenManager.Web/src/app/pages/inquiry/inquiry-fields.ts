import { Component, input, model } from '@angular/core';
import { SaveInquiryRequest } from '../../core/api.models';
import { KindergartenStore } from '../../core/kindergarten-store';
import { inject } from '@angular/core';

export function emptyInquiry(): SaveInquiryRequest {
  return {
    kindergartenId: 0, schoolYearId: 0, parentName: '', phone: null, email: null,
    childName: null, childBirthDate: null, desiredStartDate: null, source: null, notes: null,
  };
}

/** The fields of an inquiry: what the manager writes down on the first call. */
@Component({
  selector: 'app-inquiry-fields',
  templateUrl: './inquiry-fields.html',
})
export class InquiryFields {
  protected readonly store = inject(KindergartenStore);
  readonly inquiry = model.required<SaveInquiryRequest>();
  readonly errors = input<Record<string, string[]>>({});

  protected error(field: string): string | undefined {
    const key = Object.keys(this.errors()).find((k) => k.toLowerCase() === field.toLowerCase());
    return key ? this.errors()[key][0] : undefined;
  }

  protected set(field: keyof SaveInquiryRequest, value: string | number): void {
    this.inquiry.update((i) => {
      const next = { ...i, [field]: value === '' ? null : value };
      // A kindergarten not active in the new year cannot stay chosen.
      if (field === 'schoolYearId' && !this.store.activeIn(next.schoolYearId).some((k) => k.id === next.kindergartenId)) {
        next.kindergartenId = 0;
      }
      return next;
    });
  }

  /** Kindergartens that are not active in the chosen year: shown, but cannot be chosen. */
  protected notActive() {
    const active = new Set(this.kindergartens().map((k) => k.id));
    return (this.store.list() ?? []).filter((k) => !active.has(k.id));
  }

  protected notActiveNames(): string {
    return this.notActive().map((k) => k.name).join(', ');
  }

  /** The first and last day of the chosen school year, for the start date. */
  protected yearStart(): string | null {
    const y = this.store.years().find((x) => x.id === this.inquiry().schoolYearId);
    return y ? `${y.startYear}-09-01` : null;
  }

  protected yearEnd(): string | null {
    const y = this.store.years().find((x) => x.id === this.inquiry().schoolYearId);
    return y ? `${y.startYear + 1}-08-31` : null;
  }

  protected yearName(): string {
    return this.store.years().find((y) => y.id === this.inquiry().schoolYearId)?.name ?? '';
  }

  /** Kindergartens active in the chosen year. */
  protected kindergartens() {
    return this.store.activeIn(this.inquiry().schoolYearId);
  }
}
