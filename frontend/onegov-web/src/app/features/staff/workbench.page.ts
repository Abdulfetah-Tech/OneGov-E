import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ApplicationsApi } from '../../core/api/applications.api';
import { AuthService } from '../../core/auth/auth.service';
import { I18nService } from '../../core/i18n/i18n.service';

/** The queues staff work, in the order cases move through them. */
const QUEUES = ['submitted', 'under_review', 'documents_requested', 'identity_verified'] as const;

@Component({
  selector: 'app-workbench',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>{{ i18n.t('staff.title') }}</h1>

    @if (auth.user(); as user) {
      @if (!user.mfaSession) {
        <p class="notice" role="note">
          {{ user.mfaEnabled ? i18n.t('staff.mfaEnabledNotice') : i18n.t('staff.mfaOffNotice') }}
          <a routerLink="/account">{{ i18n.t('staff.accountLink') }}</a>
        </p>
      }
    }

    @switch (status()) {
      @case ('loading') {
        <p role="status">{{ i18n.t('applications.loading') }}</p>
      }
      @case ('error') {
        <p class="error" role="alert">{{ i18n.t('applications.loadError') }}</p>
      }
      @case ('ready') {
        <ul class="grid">
          @for (queue of queues; track queue) {
            <li class="card">
              <h2>{{ i18n.t('staff.queue.' + queue) }}</h2>
              <p class="big-number" [attr.aria-label]="counts()[queue] + ''">{{ counts()[queue] ?? 0 }}</p>
              <a
                class="button"
                routerLink="/applications"
                [queryParams]="{ state: queue, sort: 'oldest' }"
                >{{ i18n.t('staff.open') }}</a
              >
            </li>
          }
        </ul>
        @if (total() === 0) {
          <p>{{ i18n.t('staff.empty') }}</p>
        }
        <p>
          <a routerLink="/applications" [queryParams]="{ sort: 'oldest' }">{{ i18n.t('staff.all') }}</a>
        </p>
      }
    }
  `,
})
export class WorkbenchPage implements OnInit {
  private readonly api = inject(ApplicationsApi);
  protected readonly auth = inject(AuthService);
  protected readonly i18n = inject(I18nService);
  protected readonly queues = QUEUES;

  protected readonly status = signal<'loading' | 'ready' | 'error'>('loading');
  protected readonly counts = signal<Record<string, number>>({});
  protected readonly total = computed(() => QUEUES.reduce((sum, queue) => sum + (this.counts()[queue] ?? 0), 0));

  ngOnInit(): void {
    void this.load();
  }

  private async load(): Promise<void> {
    try {
      const rows = await firstValueFrom(this.api.summary());
      this.counts.set(Object.fromEntries(rows.map((row) => [row.state, row.count])));
      this.status.set('ready');
    } catch {
      this.status.set('error');
    }
  }
}
