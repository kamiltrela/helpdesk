import { Component, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Auth } from './shared/auth';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  readonly auth = inject(Auth);
  private router = inject(Router);

  constructor() { this.auth.ensureLoaded(); }

  async logout() {
    await this.auth.logout();
    await this.router.navigateByUrl('/login');
  }
}
