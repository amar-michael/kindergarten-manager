import { Component, input, output } from '@angular/core';
import { DEFAULT_KINDERGARTEN_COLOR, KINDERGARTEN_COLORS } from './kindergarten-color';

/** Swatches to choose the kindergarten's color, plus a custom color and the default. */
@Component({
  selector: 'app-color-picker',
  template: `
    <div class="d-flex flex-wrap align-items-center gap-2" role="radiogroup" aria-label="צבע הגן">
      @for (c of colors; track c.value) {
        <button type="button" class="swatch" role="radio"
                [style.background]="c.value" [class.selected]="isSelected(c.value)"
                [attr.aria-checked]="isSelected(c.value)" [attr.aria-label]="c.name" [title]="c.name"
                (click)="picked.emit(c.value)"></button>
      }
      <label class="swatch swatch-custom" title="צבע אחר" [class.selected]="isCustom()"
             [style.background]="isCustom() ? value() : null">
        <input type="color" class="visually-hidden" [value]="value() ?? defaultColor"
               (change)="picked.emit($any($event.target).value.toUpperCase())" aria-label="צבע אחר">
        @if (!isCustom()) { <span aria-hidden="true">+</span> }
      </label>
      <button type="button" class="btn btn-sm btn-link" (click)="picked.emit(null)" [disabled]="!value()">
        חזרה לזהב
      </button>
    </div>
  `,
})
export class ColorPicker {
  readonly value = input<string | null>(null);
  readonly picked = output<string | null>();

  protected readonly colors = KINDERGARTEN_COLORS;
  protected readonly defaultColor = DEFAULT_KINDERGARTEN_COLOR;

  protected isSelected(color: string): boolean {
    return this.value()?.toUpperCase() === color.toUpperCase();
  }

  protected isCustom(): boolean {
    const v = this.value();
    return !!v && !this.colors.some((c) => c.value.toUpperCase() === v.toUpperCase());
  }
}
