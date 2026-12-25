import { AfterViewInit, Directive, ElementRef, OnDestroy, Renderer2, inject, input } from '@angular/core';

/**
 * Makes a card foldable: the gold flourish in the corner of its header is the button, and a click on the header folds or
 * opens it. The choice is kept in the browser for each card (by its key), so a folded card
 * stays folded next time.
 *
 *   <div class="card" collapsible="settings-prices">...</div>
 *   <div class="card" collapsible="settings-template" [collapsedByDefault]="true">...</div>
 */
@Directive({ selector: '[collapsible]' })
export class Collapsible implements AfterViewInit, OnDestroy {
  /** A name that stays the same, to remember the choice. */
  readonly collapsible = input.required<string>();
  readonly collapsedByDefault = input(false);

  private readonly host = inject(ElementRef<HTMLElement>).nativeElement as HTMLElement;
  private readonly renderer = inject(Renderer2);
  private button?: HTMLButtonElement;
  private stopListening?: () => void;

  ngAfterViewInit(): void {
    const header = Array.from(this.host.children).find((c) => c.classList.contains('card-header')) as HTMLElement | undefined;
    if (!header) return;

    const button = this.renderer.createElement('button') as HTMLButtonElement;
    button.type = 'button';
    button.className = 'collapse-toggle';
    // No content: the button is the card's gold corner flourish (styles.scss).
    this.renderer.appendChild(header, button);
    this.renderer.addClass(header, 'collapsible-header');
    this.button = button;

    // A click anywhere on the header folds, except on its own buttons, links and fields.
    this.stopListening = this.renderer.listen(header, 'click', (e: MouseEvent) => {
      const target = e.target as HTMLElement;
      const control = target.closest('a, button, input, select, textarea, label');
      if (control && control !== button && !button.contains(control)) return;
      this.set(!this.host.classList.contains('is-collapsed'));
    });

    const saved = localStorage.getItem(this.storageKey());
    this.set(saved === null ? this.collapsedByDefault() : saved === '1', false);
  }

  ngOnDestroy(): void {
    this.stopListening?.();
  }

  private storageKey(): string {
    return `collapse:${this.collapsible()}`;
  }

  private set(collapsed: boolean, remember = true): void {
    this.host.classList.toggle('is-collapsed', collapsed);
    if (this.button) {
      this.button.setAttribute('aria-expanded', String(!collapsed));
      this.button.setAttribute('aria-label', collapsed ? 'פתיחה' : 'קיפול');
      this.button.title = collapsed ? 'פתיחה' : 'קיפול';
    }
    if (remember) localStorage.setItem(this.storageKey(), collapsed ? '1' : '0');
  }
}
