/** Encode user-supplied values as text, never spreadsheet formula cells.
 * Quotes/newlines are escaped according to CSV grammar. Inspect a normalized copy
 * for leading whitespace/format characters and fullwidth formula markers without
 * rewriting the original value.
 */
export function safeCsvCell(value:unknown):string {
  const raw=String(value??'');
  const normalized=raw.normalize('NFKC');
  const startsWithFormula=/^[\s\p{Cf}\p{Cc}]*[=+@-]/u.test(normalized);
  const startsWithControl=/^[\s\p{Cf}]*[\t\r\n]/u.test(normalized);
  const text=(startsWithFormula||startsWithControl?"'":"")+raw;
  return '"'+text.replace(/"/g,'""')+'"';
}
