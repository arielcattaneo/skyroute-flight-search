import { Pipe, PipeTransform } from '@angular/core';

/**
 * Formats an amount of money for display, as "USD 4,579.89". This is the one
 * place the frontend formats money, and it never rounds: the API sends every
 * amount in whole cents, so two fraction digits show it exactly.
 *
 * The currency code is shown rather than "$", because in Argentina or Chile
 * "$" means the local currency. Angular's CurrencyPipe can show the code too,
 * but in English it writes it against the number ("USD4,579.89").
 */
export function formatMoney(amount: number, currency: string): string {
  return new Intl.NumberFormat('en-US', {
    style: 'currency',
    currency,
    currencyDisplay: 'code',
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(amount);
}

/** `{{ price.total | money: price.currency }}` */
@Pipe({
  name: 'money',
})
export class MoneyPipe implements PipeTransform {
  transform(amount: number, currency: string): string {
    return formatMoney(amount, currency);
  }
}
