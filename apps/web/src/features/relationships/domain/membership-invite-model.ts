// Separate from check-in QR. No URL, phone number or customer ID is accepted.
export function validInviteCode(code:string):boolean {
  return code.length===61&&/^pertime:invite:v1:[A-Za-z0-9_-]{43}$/.test(code);
}
