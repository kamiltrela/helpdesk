import { Injectable, computed, inject, signal } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { Api } from './api';
import { Role, User } from './types';

@Injectable({ providedIn: 'root' })
export class Auth {
  private api = inject(Api);
  readonly user = signal<User | null>(null);
  readonly isStaff = computed(() => this.user()?.role === 'Agent' || this.user()?.role === 'Admin');
  readonly isAdmin = computed(() => this.user()?.role === 'Admin');
  private loaded: Promise<void> | null = null;

  /** Load the session once on startup. */
  ensureLoaded() {
    this.loaded ??= firstValueFrom(this.api.me()).then((u) => this.user.set(u), () => this.user.set(null));
    return this.loaded;
  }

  async demo(role: Role) { this.user.set(await firstValueFrom(this.api.demoLogin(role))); }
  async login(email: string, password: string) { this.user.set(await firstValueFrom(this.api.login(email, password))); }
  async logout() { await firstValueFrom(this.api.logout()); this.user.set(null); }
}

// inject() only works synchronously, so grab everything before the first await.
export const authGuard: CanActivateFn = async () => {
  const auth = inject(Auth);
  const router = inject(Router);
  await auth.ensureLoaded();
  return auth.user() ? true : router.parseUrl('/login');
};

export const staffGuard: CanActivateFn = async () => {
  const auth = inject(Auth);
  const router = inject(Router);
  await auth.ensureLoaded();
  return auth.isStaff() ? true : router.parseUrl('/tickets');
};
