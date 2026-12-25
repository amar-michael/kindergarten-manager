import { startYearOf } from './school-year';

describe('startYearOf', () => {
  it('September to August belong to the year that starts in September', () => {
    expect(startYearOf('2026-09-01')).toBe(2026);
    expect(startYearOf('2027-01-15')).toBe(2026);
    expect(startYearOf('2027-08-31')).toBe(2026);
    expect(startYearOf('2027-09-01')).toBe(2027);
  });
});
