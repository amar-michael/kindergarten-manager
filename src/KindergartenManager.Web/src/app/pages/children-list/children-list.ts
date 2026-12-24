import { DatePipe } from '@angular/common';
import { Component, DestroyRef, computed, effect, inject, input, numberAttribute, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, combineLatest, of, switchMap } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { ThemeService } from '../../core/theme.service';
import { ColorPicker } from '../../shared/color-picker';
import { monogram } from '../../shared/kindergarten-color';

@Component({
  selector: 'app-children-list',
  imports: [RouterLink, DatePipe, ColorPicker],
  templateUrl: './children-list.html',
})
export class ChildrenList {
  private readonly api = inject(ApiService);

  /** From the route: /kindergartens/:kindergartenId */
  readonly kindergartenId = input.required({ transform: numberAttribute });

  protected readonly includeLeft = signal(false);
  protected readonly failed = signal(false);

  private readonly kindergartens = toSignal(this.api.getKindergartens(), { initialValue: [] });
  protected readonly kindergarten = computed(() =>
    this.kindergartens().find((k) => k.id === this.kindergartenId()),
  );

  protected readonly monogram = monogram;
  protected readonly pickerOpen = signal(false);
  protected readonly colorError = signal(false);

  /** The color chosen in this visit, before the list is loaded again. undefined = not changed. */
  private readonly chosenColor = signal<string | null | undefined>(undefined);
  protected readonly themeColor = computed(() => {
    const chosen = this.chosenColor();
    return chosen !== undefined ? chosen : (this.kindergarten()?.themeColor ?? null);
  });

  constructor() {
    // The whole page takes the shades of the kindergarten's color.
    const theme = inject(ThemeService);
    effect(() => theme.useKindergartenColor(this.themeColor()));
    inject(DestroyRef).onDestroy(() => theme.reset());
  }

  /** Shows the new color at once, and goes back if saving fails. */
  protected saveColor(color: string | null): void {
    const previous = this.themeColor();
    this.chosenColor.set(color);
    this.colorError.set(false);
    this.api.updateKindergartenColor(this.kindergartenId(), color).subscribe({
      error: () => {
        this.chosenColor.set(previous);
        this.colorError.set(true);
      },
    });
  }

  /** Reloads whenever the kindergarten or the "include children who left" switch changes. */
  protected readonly children = toSignal(
    combineLatest([toObservable(this.kindergartenId), toObservable(this.includeLeft)]).pipe(
      switchMap(([id, includeLeft]) =>
        this.api.getChildren(id, includeLeft).pipe(
          catchError(() => {
            this.failed.set(true);
            return of([]);
          }),
        ),
      ),
    ),
  );
}
