import { Component, computed, inject, signal } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { INQUIRY_STATUS_TEXT, InquiryInfo, InquiryStatus } from './core/api.models';
import { ApiService } from './core/api.service';
import { KindergartenStore } from './core/kindergarten-store';
import { kindergartenStyle } from './shared/kindergarten-color';

/** The groups of the side menu that were opened. Every group starts closed. */
const OPEN_KEY = 'sideMenu.open';

/** The steps of an open inquiry, in order, as shown in the side menu. */
const OPEN_STATUSES: InquiryStatus[] = ['New', 'VisitScheduled', 'Visited', 'FormSent', 'FormReturned'];

function readOpen(): string[] {
  try {
    const value = JSON.parse(localStorage.getItem(OPEN_KEY) ?? '[]');
    return Array.isArray(value) ? value.filter((g) => typeof g === 'string') : [];
  } catch {
    return [];
  }
}

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  /** The side menu shows the kindergartens of the current year, and those opening next year. */
  protected readonly store = inject(KindergartenStore);
  protected readonly ganStyle = kindergartenStyle;

  private readonly api = inject(ApiService);

  /** Open groups of the side menu, kept in the browser between visits. */
  private readonly opened = signal<string[]>(readOpen());

  /** The open inquiries, for the counts by step in the side menu. */
  private readonly inquiries = signal<InquiryInfo[]>([]);
  protected readonly inquiryStatuses = computed(() =>
    OPEN_STATUSES.map((status) => ({
      status,
      text: INQUIRY_STATUS_TEXT[status],
      count: this.inquiries().filter((i) => i.status === status).length,
      // A signed form came back and the manager has to check it
      attention: this.inquiries().some((i) => i.status === status && i.formNeedsReview),
    })),
  );
  protected readonly openInquiries = computed(() => this.inquiries().length);

  protected isOpen(group: string): boolean {
    return this.opened().includes(group);
  }

  protected toggleGroup(group: string): void {
    this.opened.update((o) => (o.includes(group) ? o.filter((g) => g !== group) : [...o, group]));
    localStorage.setItem(OPEN_KEY, JSON.stringify(this.opened()));
  }

  private loadInquiries(): void {
    if (this.bare()) return;   // not on the parents' signing page
    this.api.getInquiries(false).subscribe({ next: (list) => this.inquiries.set(list), error: () => this.inquiries.set([]) });
  }

  /** On small screens the side menu opens over the page. */
  protected readonly menuOpen = signal(false);

  /** A page for parents (the signing link): shown alone, without the top bar and the menu. */
  protected readonly bare = signal(location.pathname.startsWith('/sign/'));

  constructor() {
    // Close the menu after choosing a page.
    inject(Router)
      .events.pipe(filter((e) => e instanceof NavigationEnd))
      .subscribe((e) => {
        this.menuOpen.set(false);
        this.bare.set(e.urlAfterRedirects.startsWith('/sign/'));
        // The counts change as inquiries move on: read them again after each page.
        this.loadInquiries();
      });
  }
}
