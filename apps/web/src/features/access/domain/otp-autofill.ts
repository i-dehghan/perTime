// Live SMS responses must never be auto-filled by application code.
export function isolatedOtpAutofill(testAuthentication: boolean, code: unknown): string {
  return testAuthentication === true && typeof code === 'string' && code.length === 4 && /^[0-9]{4}$/.test(code) ? code : '';
}
