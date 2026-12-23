import { DatePipe } from '@angular/common';
import { Component, computed, inject, input, numberAttribute, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, combineLatest, of, switchMap } from 'rxjs';
import { ApiService } from '../../core/api.service';

@Component({
  selector: 'app-children-list',
  imports: [RouterLink, DatePipe],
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
