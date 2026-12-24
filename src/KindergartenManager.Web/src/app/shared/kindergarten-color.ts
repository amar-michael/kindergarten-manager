/**
 * The colors that mark each kindergarten. Soft tones that sit well next to the
 * gold of the general design. The manager picks one, or any custom color.
 */
export const DEFAULT_KINDERGARTEN_COLOR = '#B8913A';

export interface ColorOption {
  value: string;
  name: string;
}

export const KINDERGARTEN_COLORS: ColorOption[] = [
  { value: '#D9A21B', name: 'חמנייה' },
  { value: '#E08E6D', name: 'אפרסק' },
  { value: '#C97B84', name: 'ורד עתיק' },
  { value: '#9C5C8A', name: 'שזיף' },
  { value: '#8E6FB5', name: 'לבנדר' },
  { value: '#6F9FC8', name: 'תכלת' },
  { value: '#4F9D9B', name: 'טורקיז' },
  { value: '#7FA37A', name: 'מרווה' },
  { value: '#B08D57', name: 'חול' },
  { value: '#5E7C99', name: 'כחול אפור' },
];

/** The color to use: the kindergarten's own, or the default gold. */
export function kindergartenColor(themeColor: string | null | undefined): string {
  return themeColor ?? DEFAULT_KINDERGARTEN_COLOR;
}

type Rgb = [number, number, number];

function toRgb(hex: string): Rgb {
  return [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16)) as Rgb;
}

function toHex(rgb: Rgb): string {
  return '#' + rgb.map((c) => Math.round(c).toString(16).padStart(2, '0')).join('').toUpperCase();
}

/** `amount` of `color` mixed into `base` (0 = all base, 1 = all color). */
function mix(color: Rgb, base: Rgb, amount: number): Rgb {
  return color.map((c, i) => base[i] + (c - base[i]) * amount) as Rgb;
}

function luminance(rgb: Rgb): number {
  const lin = (c: number) => ((c /= 255) <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4);
  return 0.2126 * lin(rgb[0]) + 0.7152 * lin(rgb[1]) + 0.0722 * lin(rgb[2]);
}

function contrastWithWhite(rgb: Rgb): number {
  return 1.05 / (luminance(rgb) + 0.05);
}

/** Black or white text, whichever reads better on the given background. */
export function textOn(hex: string): string {
  const l = luminance(toRgb(hex));
  // Contrast with white is (1.05)/(L+0.05); with near-black ink (L≈0.02) is (L+0.05)/0.07.
  return 1.05 / (l + 0.05) >= (l + 0.05) / 0.07 ? '#FFFFFF' : '#2F2A22';
}

/**
 * The shades of one color, from a very light background (50) to a deep tone (900).
 * 700 is used for buttons and links, so it is darkened until white text on it
 * is easy to read (contrast of at least 4.5, the accessibility standard).
 */
export function palette(hex: string): Record<string, string> {
  const color = toRgb(hex);
  const white: Rgb = [255, 255, 255];
  const black: Rgb = [0, 0, 0];

  let dark = color;
  for (let amount = 0.9; contrastWithWhite(dark) < 4.6 && amount > 0.2; amount -= 0.05) {
    dark = mix(color, black, amount);
  }

  return {
    '--theme-50': toHex(mix(color, white, 0.11)),
    '--theme-100': toHex(mix(color, white, 0.24)),
    '--theme-200': toHex(mix(color, white, 0.38)),
    '--theme-300': toHex(mix(color, white, 0.58)),
    '--theme-500': hex,
    '--theme-700': toHex(dark),
    '--theme-700-rgb': dark.map(Math.round).join(', '),
    '--theme-900': toHex(mix(dark, black, 0.65)),
    '--gan': hex,
    '--gan-text': textOn(hex),
  };
}

/** The CSS variables a page sets so that its accents follow the kindergarten. */
export function kindergartenStyle(themeColor: string | null | undefined): Record<string, string> {
  const color = kindergartenColor(themeColor);
  return { '--gan': color, '--gan-text': textOn(color) };
}

/** The letter shown in the round badge: the first letter of the name after "גן". */
export function monogram(name: string): string {
  const word = name.replace(/^גן\s+/, '').replace(/^ה(?=\S{2,})/, '');
  return word.charAt(0) || name.charAt(0);
}
