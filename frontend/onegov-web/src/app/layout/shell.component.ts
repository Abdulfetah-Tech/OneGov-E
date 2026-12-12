import { ChangeDetectionStrategy, Component, effect, inject, untracked } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../core/auth/auth.service';
import { I18nService, LANG_LABELS, Lang, SUPPORTED_LANGS } from '../core/i18n/i18n.service';
import { NotificationsService } from '../core/notifications/notifications.service';

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <a class="skip-link" href="#main">{{ i18n.t('nav.skip') }}</a>

    <p class="notice" role="note">{{ i18n.t('app.prototypeNotice') }}</p>

    <header class="header">
      <a class="brand" routerLink="/" aria-label="OneGov">OneGov</a>

      <nav aria-label="Main">
        <a routerLink="/" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }">{{
          i18n.t('nav.home')
        }}</a>
        <a routerLink="/services" routerLinkActive="active">{{ i18n.t('nav.services') }}</a>
        @if (auth.isSignedIn()) {
          <a routerLink="/applications" routerLinkActive="active">{{ i18n.t('applications.nav') }}</a>
        }
        @if (auth.hasPermission('application:read_agency')) {
          <a routerLink="/staff" routerLinkActive="active">{{ i18n.t('staff.nav') }}</a>
        }
        @if (auth.hasPermission('user:manage')) {
          <a routerLink="/admin/staff" routerLinkActive="active">{{ i18n.t('admin.nav') }}</a>
        }
      </nav>

      <div class="account-links">
        @if (auth.user(); as user) {
          <a routerLink="/notifications" routerLinkActive="active" [attr.aria-label]="bellLabel()">
            {{ i18n.t('notifications.nav') }}
            @if (notifications.unread() > 0) {
              <span class="count">{{ notifications.unread() }}</span>
            }
          </a>
          <a routerLink="/account" routerLinkActive="active">{{ user.displayName }}</a>
          <button type="button" class="link-button" (click)="signOut()">{{ i18n.t('auth.signOut') }}</button>
        } @else {
          <a routerLink="/sign-in" routerLinkActive="active">{{ i18n.t('auth.signIn.title') }}</a>
          <a routerLink="/register" routerLinkActive="active">{{ i18n.t('auth.register.title') }}</a>
        }
      </div>

      <div class="languages" role="group" [attr.aria-label]="i18n.t('lang.label')">
        @for (code of langs; track code) {
          <button
            type="button"
            [attr.lang]="code"
            [attr.aria-pressed]="i18n.lang() === code"
            (click)="choose(code)"
          >
            {{ labels[code] }}
          </button>
        }
      </div>
    </header>

    <main id="main" tabindex="-1">
      <router-outlet />
    </main>

    <footer class="footer">{{ i18n.t('app.tagline') }}</footer>
  `,
})
export class ShellComponent {
  protected readonly i18n = inject(I18nService);
  protected readonly auth = inject(AuthService);
  protected readonly notifications = inject(NotificationsService);
  private readonly router = inject(Router);
  protected readonly langs = SUPPORTED_LANGS;
  protected readonly labels = LANG_LABELS;

  constructor() {
    // While someone is signed in, keep the bell's unread count fresh.
    effect((onCleanup) => {
      if (!this.auth.isSignedIn()) {
        untracked(() => this.notifications.reset());
        return;
      }
      untracked(() => void this.notifications.refresh());
      const timer = setInterval(() => void this.notifications.refresh(), 60_000);
      onCleanup(() => clearInterval(timer));
    });
  }

  protected bellLabel(): string {
    const count = this.notifications.unread();
    return count > 0
      ? `${this.i18n.t('notifications.nav')} (${count} ${this.i18n.t('notifications.unreadWord')})`
      : this.i18n.t('notifications.nav');
  }

  protected choose(lang: Lang): void {
    void this.i18n.use(lang);
  }

  protected async signOut(): Promise<void> {
    await this.auth.logout();
    await this.router.navigateByUrl('/');
  }
}
