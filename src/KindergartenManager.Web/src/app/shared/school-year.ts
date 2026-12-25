/** The calendar year in which the school year of a date starts: 2026 for September 2026 to August 2027. */
export function startYearOf(date: string | Date): number {
  const d = typeof date === 'string' ? new Date(`${date.slice(0, 10)}T00:00:00`) : date;
  return d.getMonth() >= 8 ? d.getFullYear() : d.getFullYear() - 1;
}
