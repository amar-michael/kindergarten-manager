import { monthlyPrice } from './renewal';

describe('monthlyPrice', () => {
  it('applies a fixed or percent discount, like the server', () => {
    expect(monthlyPrice(4100, 'None', 0)).toBe(4100);
    expect(monthlyPrice(4100, 'Fixed', 300)).toBe(3800);
    expect(monthlyPrice(3900, 'Percent', 10)).toBe(3510);
  });

  it('is never below zero', () => {
    expect(monthlyPrice(100, 'Fixed', 300)).toBe(0);
  });
});
