import { Component, input, model } from '@angular/core';
import { FormChild, FormDetails, FormParent, FormPickup } from '../core/api.models';

/**
 * The child's and the parents' details of a registration form. The parents fill them
 * in through the link; the manager checks and corrects them before approving. With
 * "compare", a changed field shows what is in the system now.
 */
@Component({
  selector: 'app-details-editor',
  templateUrl: './details-editor.html',
})
export class DetailsEditor {
  readonly details = model.required<FormDetails>();
  /** Errors by field, as the server names them: "child.birthDate", "parents[0].phone". */
  readonly errors = input<Record<string, string[]>>({});
  /** The details in the system now, to show what changed. */
  readonly compare = input<FormDetails | null>(null);
  readonly disabled = input(false);

  protected error(field: string): string | undefined {
    return this.errors()[field]?.[0];
  }

  protected readonly healthFunds = ['כללית', 'מכבי', 'מאוחדת', 'לאומית'];
  protected readonly maxPickups = 5;

  protected setChild(field: keyof FormChild, value: string | boolean | null): void {
    this.details.update((d) => ({ ...d, child: { ...d.child, [field]: value === '' ? null : value } }));
  }

  protected setAddress(value: string): void {
    this.details.update((d) => ({ ...d, address: value || null }));
  }

  protected setPickup(index: number, field: keyof FormPickup, value: string): void {
    this.details.update((d) => ({
      ...d,
      pickups: (d.pickups ?? []).map((p, i) => (i === index ? { ...p, [field]: field === 'relation' ? value || null : value } : p)),
    }));
  }

  protected addPickup(): void {
    this.details.update((d) => ({ ...d, pickups: [...(d.pickups ?? []), { name: '', relation: null, phone: '' }] }));
  }

  protected removePickup(index: number): void {
    this.details.update((d) => ({ ...d, pickups: (d.pickups ?? []).filter((_, i) => i !== index) }));
  }

  /** The pickup list in one line, to compare with what is in the system. */
  protected pickupsText(d: FormDetails | null): string {
    return (d?.pickups ?? []).map((p) => `${p.name} ${p.phone}`).join(', ');
  }

  protected setParent(index: number, field: keyof FormParent, value: string): void {
    this.details.update((d) => ({
      ...d,
      parents: d.parents.map((p, i) => (i === index ? { ...p, [field]: value || null } : p)),
    }));
  }

  protected addParent(): void {
    this.details.update((d) => ({
      ...d,
      parents: [...d.parents, { firstName: '', lastName: d.child.lastName, nationalId: null, phone: null, email: null }],
    }));
  }

  protected removeParent(index: number): void {
    this.details.update((d) => ({ ...d, parents: d.parents.filter((_, i) => i !== index) }));
  }

  /** What the system has now for a field, if it is different; otherwise null. */
  protected was(path: 'child' | number, field: string): string | null {
    const compare = this.compare();
    if (!compare) {
      return null;
    }
    if (path === 'child' && field === 'address') {
      const a = compare.address ?? '';
      const b = this.details().address ?? '';
      return a !== b ? a || '(ריק)' : null;
    }
    if (path === 'child' && field === 'pickups') {
      const a = this.pickupsText(compare);
      return a !== this.pickupsText(this.details()) ? a || '(אין)' : null;
    }
    if (path === 'child' && field === 'photoConsent') {
      const a = compare.child.photoConsent;
      const b = this.details().child.photoConsent;
      return (a ?? null) !== (b ?? null) ? (a === true ? 'מאשרים' : a === false ? 'לא מאשרים' : '(לא נשאל)') : null;
    }
    const before = path === 'child' ? compare.child : compare.parents[path];
    const now = path === 'child' ? this.details().child : this.details().parents[path];
    const a = (before as unknown as Record<string, string | null> | undefined)?.[field] ?? '';
    const b = (now as unknown as Record<string, string | null> | undefined)?.[field] ?? '';
    return a !== b ? a || '(ריק)' : null;
  }
}
