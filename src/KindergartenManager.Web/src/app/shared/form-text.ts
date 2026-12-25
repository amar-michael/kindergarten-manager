import { Component, computed, input } from '@angular/core';

/** One line of a registration form: a heading ("# ..."), text, or an empty line between parts. */
export interface FormLine {
  kind: 'heading' | 'text' | 'gap';
  text: string;
}

/** The form's text as lines. It is plain text (never HTML), so nothing in it can run as code. */
export function formLines(content: string): FormLine[] {
  return content.split('\n').map((line) => {
    const trimmed = line.trim();
    if (!trimmed) {
      return { kind: 'gap', text: '' };
    }
    return trimmed.startsWith('#') ? { kind: 'heading', text: trimmed.replace(/^#+\s*/, '') } : { kind: 'text', text: line };
  });
}

/**
 * Shows the text of a registration form. Fields left in the text, such as
 * [שם הילד] or {{שם הילד}}, are marked, so that a missing detail is seen.
 */
@Component({
  selector: 'app-form-text',
  template: `
    @for (line of lines(); track $index) {
      @switch (line.kind) {
        @case ('heading') { <h3 class="h6 fw-bold mt-3 mb-2 form-heading">{{ line.text }}</h3> }
        @case ('gap') { <div class="mb-2"></div> }
        @default {
          <p class="mb-1">
            @for (part of parts(line.text); track $index) {
              @if (part.blank) {
                <span class="form-blank" [title]="'חסר: ' + part.text"><span class="form-blank-label">{{ part.text }}</span></span>
              } @else if (part.field) { <mark class="form-field">{{ part.text }}</mark> } @else { {{ part.text }} }
            }
          </p>
        }
      }
    }
  `,
  styles: `
    .form-heading { color: var(--theme-700, #7a5f1f); }
    .form-field { background: var(--theme-100, #f6edd5); border-radius: 0.25rem; padding: 0 0.2rem; }
    /* A missing detail: a line to fill in by hand, with the name of the detail small and faint */
    .form-blank { display: inline-block; min-width: 9rem; border-bottom: 1px solid #555; text-align: center; vertical-align: bottom; line-height: 1.1; }
    .form-blank-label { font-size: 0.65rem; color: #b08a2e; }
    @media print { .form-blank-label { visibility: hidden; } }
  `,
})
export class FormText {
  readonly content = input.required<string>();
  protected readonly lines = computed(() => formLines(this.content()));

  /** Text, template fields ({{שם הילד}}) and missing details ([שם הילד], shown as a line to fill in by hand). */
  protected parts(text: string): { text: string; field: boolean; blank: boolean }[] {
    return text
      .split(/(\{\{[^{}]+\}\}|\[[^\[\]]+\])/)
      .filter((p) => p !== '')
      .map((p) => {
        const blank = /^\[.*\]$/.test(p);
        return { text: blank ? p.slice(1, -1) : p, field: blank || /^\{\{.*\}\}$/.test(p), blank };
      });
  }
}
