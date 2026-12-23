import { Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, of } from 'rxjs';
import { ApiService } from '../../core/api.service';

@Component({
  selector: 'app-kindergarten-list',
  imports: [RouterLink],
  templateUrl: './kindergarten-list.html',
})
export class KindergartenList {
  private readonly api = inject(ApiService);

  protected readonly failed = signal(false);

  /** undefined while loading. */
  protected readonly kindergartens = toSignal(
    this.api.getKindergartens().pipe(
      catchError(() => {
        this.failed.set(true);
        return of([]);
      }),
    ),
  );
}
