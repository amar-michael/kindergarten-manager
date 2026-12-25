import { LatePickupOptionInfo, ValidationProblem } from '../core/api.models';
import { HttpErrorResponse } from '@angular/common/http';

/** "16:30:00" → "16:30". */
export function hhmm(time: string | null | undefined): string {
  return time ? time.slice(0, 5) : '';
}

/** "חצי שעה · עד 16:30 · ‏300 ₪", for a list of tiers. */
export function tierLabel(o: LatePickupOptionInfo): string {
  const until = o.untilTime ? ` · עד ${hhmm(o.untilTime)}` : '';
  return `${o.name}${until} · ${o.monthlyPrice.toLocaleString('he-IL')} ₪`;
}

export const DAY_NAMES = ['ראשון', 'שני', 'שלישי', 'רביעי', 'חמישי', 'שישי', 'שבת'];

/** The first error message in an API error response, or a general one. */
export function errorMessage(error: HttpErrorResponse, fallback = 'השמירה נכשלה. נסו שוב.'): string {
  const problem = error.error as ValidationProblem | null;
  const first = problem?.errors ? Object.values(problem.errors)[0]?.[0] : undefined;
  return first ?? problem?.detail ?? fallback;
}
