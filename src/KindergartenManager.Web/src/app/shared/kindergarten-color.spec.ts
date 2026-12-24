import { describe, expect, it } from 'vitest';
import { DEFAULT_KINDERGARTEN_COLOR, kindergartenStyle, monogram, palette, textOn } from './kindergarten-color';

describe('kindergarten color', () => {
  it('uses the default gold when no color was chosen', () => {
    expect(kindergartenStyle(null)['--gan']).toBe(DEFAULT_KINDERGARTEN_COLOR);
    expect(kindergartenStyle('#8E6FB5')['--gan']).toBe('#8E6FB5');
  });

  it('picks white text on dark colors and dark text on light ones', () => {
    expect(textOn('#5E7C99')).toBe('#FFFFFF');
    expect(textOn('#F6EDD5')).toBe('#2F2A22');
  });

  it('takes the monogram from the name after "גן ה"', () => {
    expect(monogram('גן החמניות')).toBe('ח');
    expect(monogram('גן הפרפרים')).toBe('פ');
    expect(monogram('גן שושנים')).toBe('ש');
  });
});

describe('palette', () => {
  it('keeps buttons readable: white text on the 700 shade has contrast of at least 4.5', () => {
    const contrast = (hex: string) => {
      const lin = (c: number) => ((c /= 255) <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4);
      const [r, g, b] = [1, 3, 5].map((i) => lin(parseInt(hex.slice(i, i + 2), 16)));
      return 1.05 / (0.2126 * r + 0.7152 * g + 0.0722 * b + 0.05);
    };
    for (const color of ['#D9A21B', '#6F9FC8', '#7FA37A', '#FFFF00', '#5E7C99']) {
      expect(contrast(palette(color)['--theme-700'])).toBeGreaterThanOrEqual(4.5);
    }
  });

  it('makes a light background and keeps the chosen color as the accent', () => {
    const p = palette('#8E6FB5');
    expect(p['--theme-500']).toBe('#8E6FB5');
    expect(p['--theme-50']).toMatch(/^#[E-F][A-F0-9][E-F][A-F0-9][E-F][A-F0-9]$/);
  });
});
