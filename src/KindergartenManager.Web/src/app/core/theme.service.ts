import { DOCUMENT, Injectable, inject } from '@angular/core';
import { palette } from '../shared/kindergarten-color';

/**
 * Colors the whole app in the shades of one kindergarten's color: background,
 * buttons, links, tables and headers. It sets CSS variables on the <html>
 * element, and styles.scss builds every color from those variables.
 * With no color, the variables are removed and the default gold returns.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly root = inject(DOCUMENT).documentElement;
  private applied: string[] = [];

  useKindergartenColor(themeColor: string | null | undefined): void {
    this.reset();
    if (!themeColor) {
      return;
    }
    for (const [name, value] of Object.entries(palette(themeColor))) {
      this.root.style.setProperty(name, value);
      this.applied.push(name);
    }
  }

  reset(): void {
    for (const name of this.applied) {
      this.root.style.removeProperty(name);
    }
    this.applied = [];
  }
}
