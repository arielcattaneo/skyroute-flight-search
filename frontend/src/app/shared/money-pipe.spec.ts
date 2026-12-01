import { formatMoney } from './money-pipe';

// Intl separates the code from the number with a no-break space.
const NBSP = ' ';

describe('formatMoney', () => {
  it('shows the currency code, thousands separators and two decimals', () => {
    expect(formatMoney(4579.89, 'USD')).toBe(`USD${NBSP}4,579.89`);
  });

  it('keeps trailing zeros in the cents', () => {
    expect(formatMoney(115, 'USD')).toBe(`USD${NBSP}115.00`);
    expect(formatMoney(29.9, 'USD')).toBe(`USD${NBSP}29.90`);
  });

  it('shows whole-cent amounts exactly, including ones binary floating point cannot hold', () => {
    // 0.1 + 0.2 style values: 1526.63 has no exact binary form.
    expect(formatMoney(1526.63, 'USD')).toBe(`USD${NBSP}1,526.63`);
    expect(formatMoney(29.99, 'USD')).toBe(`USD${NBSP}29.99`);
  });
});
