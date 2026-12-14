const inr = new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR' });

/** Formats a number as Indian rupees, e.g. ₹1,00,000.00 */
export const money = (n: number) => inr.format(n);

/** Mirrors the backend rule: positive, at most 100,000,000, at most two decimals. */
export const isValidAmount = (s: string) =>
  Number(s) > 0 && Number(s) <= 100000000 && /^\d+(\.\d{1,2})?$/.test(s);
