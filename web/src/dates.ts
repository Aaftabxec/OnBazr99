/** Date helpers for the yearly fee. A payment buys exactly one year, counted with the calendar (Date), not a fixed number of days. */

export const dayText = (d: Date | string) =>
  new Date(d).toLocaleDateString(undefined, { day: 'numeric', month: 'long', year: 'numeric' })

export const whenText = (d: Date | string) =>
  new Date(d).toLocaleString(undefined, { day: 'numeric', month: 'short', year: 'numeric', hour: 'numeric', minute: '2-digit' })

/** The same day and time one year later. 29 Feb moves to 28 Feb in a year without it. */
export function oneYearAfter(d: Date | string): Date {
  const x = new Date(d), month = x.getMonth()
  x.setFullYear(x.getFullYear() + 1)
  if (x.getMonth() !== month) x.setDate(0)   // 29 Feb rolled into March: step back to the last day of February
  return x
}

/** The payment date, worked back from the due date (a payment is always exactly one year). */
export function oneYearBefore(d: Date | string): Date {
  const x = new Date(d), month = x.getMonth()
  x.setFullYear(x.getFullYear() - 1)
  if (x.getMonth() !== month) x.setDate(0)
  return x
}
