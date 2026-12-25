import { CurrencyPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, computed, effect, inject, input, numberAttribute, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { DiscountType, REGISTRATION_STATUS_TEXT, RenewalRow, RenewalsInfo, RenewalTerms } from '../../core/api.models';
import { ApiService } from '../../core/api.service';
import { KindergartenStore } from '../../core/kindergarten-store';
import { ThemeService } from '../../core/theme.service';
import { errorMessage, tierLabel } from '../../shared/late-pickup';

/** What the manager sets for one child in the new year. */
interface Draft {
  selected: boolean;
  depositAmount: number;
  depositPaid: boolean;
  basePrice: number;
  discountType: DiscountType;
  discountValue: number;
  latePickupOptionId: number | null;
}

/** The base price after the discount, as the server calculates it (PricingAgreement.MonthlyPrice). */
export function monthlyPrice(basePrice: number, type: DiscountType, value: number): number {
  const price = type === 'Fixed' ? basePrice - value : type === 'Percent' ? (basePrice * (100 - value)) / 100 : basePrice;
  return Math.max(0, Math.round(price * 100) / 100);
}

/**
 * Renewal for a school year: the manager approves, for each child who continues,
 * the price and late pickup tier of the new year. A child who is not renewed is
 * not charged in that year. A child who does not continue is marked as leaving.
 */
@Component({
  selector: 'app-renewal',
  imports: [RouterLink, CurrencyPipe],
  templateUrl: './renewal.html',
})
export class RenewalPage {
  private readonly api = inject(ApiService);
  private readonly store = inject(KindergartenStore);

  readonly kindergartenId = input.required({ transform: numberAttribute });
  readonly schoolYearId = input.required({ transform: numberAttribute });

  protected readonly kindergarten = computed(() => this.store.list()?.find((k) => k.id === this.kindergartenId()));
  protected readonly info = signal<RenewalsInfo | null>(null);
  protected readonly drafts = signal<Record<number, Draft>>({});
  protected readonly error = signal<string | null>(null);
  protected readonly saving = signal(false);
  protected readonly savedCount = signal(0);

  protected readonly tierLabel = tierLabel;
  protected readonly statusText = REGISTRATION_STATUS_TEXT;
  protected readonly monthlyPrice = monthlyPrice;

  protected readonly pending = computed(() => (this.info()?.children ?? []).filter((r) => !r.renewed));
  protected readonly renewed = computed(() => (this.info()?.children ?? []).filter((r) => r.renewed));
  protected readonly selectedCount = computed(() => this.pending().filter((r) => this.drafts()[r.childId]?.selected).length);
  protected readonly allSelected = computed(() => this.pending().length > 0 && this.selectedCount() === this.pending().length);

  constructor() {
    const theme = inject(ThemeService);
    effect(() => theme.useKindergartenColor(this.kindergarten()?.themeColor));
    inject(DestroyRef).onDestroy(() => theme.reset());

    effect(() => {
      const kindergartenId = this.kindergartenId();
      const schoolYearId = this.schoolYearId();
      this.api.getRenewals(kindergartenId, schoolYearId).subscribe({
        next: (info) => this.show(info),
        error: (e: HttpErrorResponse) => this.error.set(errorMessage(e, 'לא הצלחנו לטעון את רשימת החידוש.')),
      });
    });
  }

  /** Shows the list. Each child waiting for renewal starts from the suggestion, selected. */
  private show(info: RenewalsInfo): void {
    this.info.set(info);
    const drafts: Record<number, Draft> = {};
    for (const row of info.children.filter((r) => !r.renewed)) {
      const s = row.suggested;
      drafts[row.childId] = {
        selected: true,
        depositAmount: s.depositAmount,
        depositPaid: false,
        basePrice: s.basePrice,
        discountType: s.discountType,
        discountValue: s.discountValue,
        latePickupOptionId: s.latePickupOptionId,
      };
    }
    this.drafts.set(drafts);
  }

  protected draft(row: RenewalRow): Draft {
    return this.drafts()[row.childId];
  }

  protected update(row: RenewalRow, change: Partial<Draft>): void {
    this.drafts.update((d) => ({ ...d, [row.childId]: { ...d[row.childId], ...change } }));
  }

  protected selectAll(selected: boolean): void {
    this.drafts.update((d) => Object.fromEntries(Object.entries(d).map(([id, draft]) => [id, { ...draft, selected }])));
  }

  protected discountText(t: RenewalTerms): string {
    if (t.discountType === 'Percent') {
      return `${t.discountValue}%`;
    }
    return t.discountType === 'Fixed' ? `${t.discountValue} ₪` : '';
  }

  protected approve(): void {
    const children = this.pending()
      .filter((r) => this.drafts()[r.childId]?.selected)
      .map((r) => {
        const d = this.drafts()[r.childId];
        return {
          childId: r.childId,
          basePrice: d.basePrice,
          discountType: d.discountType,
          discountValue: d.discountType === 'None' ? 0 : d.discountValue,
          latePickupOptionId: d.latePickupOptionId,
          depositAmount: d.depositAmount,
          depositPaid: d.depositPaid,
        };
      });
    if (!children.length) {
      return;
    }

    this.saving.set(true);
    this.error.set(null);
    this.api.renew(this.kindergartenId(), this.schoolYearId(), children).subscribe({
      next: (info) => {
        this.saving.set(false);
        this.savedCount.set(children.length);
        this.show(info);
      },
      error: (e: HttpErrorResponse) => {
        this.saving.set(false);
        this.error.set(errorMessage(e, 'האישור נכשל. נסו שוב.'));
      },
    });
  }

  protected notContinuing(row: RenewalRow): void {
    this.error.set(null);
    this.api.markNotContinuing(this.kindergartenId(), this.schoolYearId(), row.childId).subscribe({
      next: (info) => this.show(info),
      error: (e: HttpErrorResponse) => this.error.set(errorMessage(e)),
    });
  }
}
