import { OperationsApi } from '../live/operations-api';
import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { firstValueFrom, timeout } from 'rxjs';

export type AccountRole = 'customer' | 'provider' | 'admin';
export interface AccountIdentity { accountId: string; role: AccountRole; displayName?: string; maskedMobile?: string }
export interface OtpRequest { challengeId: string; resendSeconds: number; expiresSeconds: number; testCode?: string }
export interface AccessMode { testAuthentication: boolean; adminPasswordEnabled: boolean; independentSessions?: boolean }

@Injectable({providedIn: 'root'})
export class IdentityApi {
  private readonly http = inject(HttpClient);
  private readonly operations = inject(OperationsApi);
  private readonly base = '/api/v1/identity';
  private readonly headers = new HttpHeaders({'X-PerTime-Identity': '1'});
  // Challenge/navigation state is deliberately memory-only, never localStorage or URL.
  pending: { mobile: string; role: AccountRole; challengeId: string; resendAt: number; displayName?: string; testCode?: string } | null = null;

  accessMode(): Promise<AccessMode> {
    return firstValueFrom(this.http.get<AccessMode>(this.base + '/access-mode').pipe(timeout(8000)));
  }

  async signInAdmin(username: string, password: string): Promise<AccountIdentity> {
    const result = await firstValueFrom(this.http.post<AccountIdentity>(this.base + '/admin/login',
      {username, password}, {headers: this.headers}).pipe(timeout(15000)));
    this.pending = null;
    return result;
  }

  async request(mobile: string, role: AccountRole, displayName?: string): Promise<void> {
    const result = await firstValueFrom(this.http.post<OtpRequest>(this.base + '/otp/request', {mobile, role}, {headers: this.headers}).pipe(timeout(15000)));
    this.pending = {mobile, role, challengeId: result.challengeId, resendAt: Date.now() + result.resendSeconds * 1000, displayName,
      testCode: typeof result.testCode === 'string' && /^[0-9]{4}$/.test(result.testCode) ? result.testCode : undefined};
  }

  async verify(code: string, role: AccountRole): Promise<AccountIdentity> {
    const pending = this.pending;
    if (!pending || pending.role !== role) throw new Error('No matching challenge.');
    const registration = role !== 'admin' && pending.displayName !== undefined;
    const result = await firstValueFrom(this.http.post<AccountIdentity>(this.base + (registration ? '/' + role + '/register' : '/otp/verify'), {
      mobile: pending.mobile, challengeId: pending.challengeId, code, role, displayName: pending.displayName
    }, {headers: this.headers}).pipe(timeout(15000)));
    this.pending = null;
    return result;
  }

  me(role?: AccountRole): Promise<AccountIdentity> {
    return firstValueFrom(this.http.get<AccountIdentity>(this.base + '/me', role ? {headers: this.headers.set('X-PerTime-Panel',role)} : {}).pipe(timeout(8000)));
  }

  async logout(): Promise<void> {
    await firstValueFrom(this.http.post<void>(this.base + '/logout', {}, {headers: this.headers}).pipe(timeout(8000)));
    this.pending=null;
    this.operations.selectedBusinessId=null;
  }
}
