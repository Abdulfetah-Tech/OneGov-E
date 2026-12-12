import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AdminApi, AgencyItem, StaffMember } from '../../core/api/admin.api';
import { AuthService } from '../../core/auth/auth.service';
import { errorKey, problemCode } from '../../core/auth/auth.utils';
import { localized } from '../../core/forms/form-model';
import { I18nService } from '../../core/i18n/i18n.service';

const CASE_ROLES = ['officer', 'approver'];
const ALL_ROLES = ['officer', 'approver', 'agency_admin', 'platform_admin'];

@Component({
  selector: 'app-staff-admin',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>{{ i18n.t('admin.title') }}</h1>

    @if (auth.user(); as user) {
      @if (!user.mfaSession) {
        <p class="notice" role="note">
          {{ user.mfaEnabled ? i18n.t('staff.mfaEnabledNotice') : i18n.t('staff.mfaOffNotice') }}
          <a routerLink="/account">{{ i18n.t('staff.accountLink') }}</a>
        </p>
      }
    }

    <section class="card" aria-labelledby="find-heading">
      <h2 id="find-heading">{{ i18n.t('admin.findTitle') }}</h2>
      <form class="form" (submit)="find($event)" novalidate>
        <div class="field">
          <label for="lookup-email">{{ i18n.t('admin.emailLabel') }}</label>
          <p id="lookup-hint" class="hint">{{ i18n.t('admin.emailHint') }}</p>
          <input
            id="lookup-email"
            type="email"
            maxlength="254"
            autocomplete="off"
            aria-describedby="lookup-hint"
            [value]="email()"
            (input)="email.set($any($event.target).value)"
          />
        </div>
        @if (lookupError(); as text) {
          <p class="error" role="alert">{{ text }}</p>
        }
        <button type="submit" class="button" [disabled]="busy()">{{ i18n.t('admin.find') }}</button>
      </form>
    </section>

    @if (selected(); as person) {
      <section class="card" aria-labelledby="manage-heading">
        <h2 id="manage-heading">{{ i18n.t('admin.managing') }}: {{ person.displayName }}</h2>
        <p class="meta">
          {{ person.email }}<br />
          <strong>{{ i18n.t('admin.currentRole') }}:</strong>
          {{ person.role ? i18n.t('role.' + person.role) : i18n.t('admin.noRole') }}
          @if (person.agencyId) {
            ({{ agencyName(person.agencyId) }})
          }
          <br />
          {{ person.isActive ? i18n.t('admin.activeYes') : i18n.t('admin.activeNo') }} &middot;
          {{ person.mfaEnabled ? i18n.t('admin.mfaOn') : i18n.t('admin.mfaOff') }}
        </p>

        <div class="form">
          <div class="field">
            <label for="role-select">{{ i18n.t('admin.roleLabel') }}</label>
            <select id="role-select" [disabled]="busy() || !person.isActive" (change)="role.set($any($event.target).value)">
              <option value="" [selected]="role() === ''">{{ i18n.t('admin.noRole') }}</option>
              @for (name of grantable(); track name) {
                <option [value]="name" [selected]="role() === name">{{ i18n.t('role.' + name) }}</option>
              }
            </select>
          </div>

          @if (needsAgencyChoice()) {
            <div class="field">
              <label for="agency-select">{{ i18n.t('admin.agencyLabel') }}</label>
              <select id="agency-select" [disabled]="busy()" (change)="agencyId.set($any($event.target).value)">
                <option value="" [selected]="agencyId() === ''">{{ i18n.t('admin.chooseAgency') }}</option>
                @for (agency of agencies(); track agency.id) {
                  <option [value]="agency.id" [selected]="agencyId() === agency.id">{{ agencyLabel(agency) }}</option>
                }
              </select>
            </div>
          }
        </div>

        <p class="hint">{{ i18n.t('admin.roleNote') }}</p>

        @if (message(); as text) {
          <p class="notice" role="status">{{ text }}</p>
        }
        @if (error(); as text) {
          <p class="error" role="alert">{{ text }}</p>
        }

        <div class="actions">
          <button type="button" class="button" [disabled]="busy() || !person.isActive" (click)="save()">
            {{ i18n.t('admin.save') }}
          </button>
          @if (person.role) {
            <button type="button" [disabled]="busy() || !person.isActive" (click)="removeRole()">
              {{ i18n.t('admin.removeRole') }}
            </button>
          }
          <button type="button" [disabled]="busy()" (click)="toggleActive()">
            {{ person.isActive ? i18n.t('admin.disable') : i18n.t('admin.enable') }}
          </button>
        </div>
      </section>
    }

    <section class="card" aria-labelledby="staff-heading">
      <h2 id="staff-heading">{{ i18n.t('admin.listTitle') }}</h2>
      @switch (status()) {
        @case ('loading') {
          <p role="status">{{ i18n.t('applications.loading') }}</p>
        }
        @case ('error') {
          <p class="error" role="alert">{{ i18n.t('applications.loadError') }}</p>
        }
        @case ('ready') {
          @if (staff().length === 0) {
            <p>{{ i18n.t('admin.listEmpty') }}</p>
          } @else {
            <ul class="people">
              @for (member of staff(); track member.id) {
                <li>
                  <strong>{{ member.displayName }}</strong>
                  <span class="hint">
                    {{ member.email }} &middot; {{ member.role ? i18n.t('role.' + member.role) : '' }}
                    @if (member.agencyId) {
                      &middot; {{ agencyName(member.agencyId) }}
                    }
                    @if (!member.isActive) {
                      &middot; {{ i18n.t('admin.activeNo') }}
                    }
                  </span>
                  <button type="button" (click)="manage(member)">{{ i18n.t('admin.manage') }}</button>
                </li>
              }
            </ul>
          }
        }
      }
    </section>
  `,
})
export class StaffAdminPage implements OnInit {
  private readonly api = inject(AdminApi);
  protected readonly auth = inject(AuthService);
  protected readonly i18n = inject(I18nService);

  protected readonly status = signal<'loading' | 'ready' | 'error'>('loading');
  protected readonly staff = signal<StaffMember[]>([]);
  protected readonly agencies = signal<AgencyItem[]>([]);

  protected readonly email = signal('');
  protected readonly lookupError = signal<string | null>(null);
  protected readonly selected = signal<StaffMember | null>(null);
  protected readonly role = signal('');
  protected readonly agencyId = signal('');
  protected readonly busy = signal(false);
  protected readonly message = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);

  protected readonly isPlatform = computed(() => this.auth.user()?.roles.includes('platform_admin') ?? false);
  protected readonly grantable = computed(() => (this.isPlatform() ? ALL_ROLES : CASE_ROLES));

  /** Platform administrators choose an agency. Agency administrators always assign within their own, which the server fills in. */
  protected readonly needsAgencyChoice = computed(
    () => this.isPlatform() && this.role() !== '' && this.role() !== 'platform_admin',
  );

  ngOnInit(): void {
    void this.load();
  }

  protected agencyName(id: string): string {
    const agency = this.agencies().find((a) => a.id === id);
    return agency ? this.agencyLabel(agency) : '';
  }

  protected agencyLabel(agency: AgencyItem): string {
    return `${localized(agency.name, this.i18n.lang())} (${agency.code})`;
  }

  protected async find(event: Event): Promise<void> {
    event.preventDefault();
    const email = this.email().trim();
    if (!email || this.busy()) {
      return;
    }
    this.busy.set(true);
    this.lookupError.set(null);
    try {
      this.manage(await firstValueFrom(this.api.lookup(email)));
    } catch (error) {
      this.selected.set(null);
      this.lookupError.set(
        error instanceof HttpErrorResponse && error.status === 404
          ? this.i18n.t('admin.notFound')
          : this.i18n.t(errorKey(problemCode(error))),
      );
    } finally {
      this.busy.set(false);
    }
  }

  protected manage(member: StaffMember): void {
    this.selected.set(member);
    this.role.set(member.role ?? '');
    this.agencyId.set(member.agencyId ?? '');
    this.message.set(null);
    this.error.set(null);
  }

  protected async save(): Promise<void> {
    const person = this.selected();
    if (!person) {
      return;
    }
    const agency = this.needsAgencyChoice() ? this.agencyId() || null : null;
    await this.change(() => this.api.assign(person.id, this.role() || null, agency));
  }

  protected async removeRole(): Promise<void> {
    const person = this.selected();
    if (person) {
      this.role.set('');
      await this.change(() => this.api.assign(person.id, null, null));
    }
  }

  protected async toggleActive(): Promise<void> {
    const person = this.selected();
    if (person) {
      await this.change(() => (person.isActive ? this.api.disable(person.id) : this.api.enable(person.id)));
    }
  }

  private async change(call: () => ReturnType<AdminApi['assign']>): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    this.message.set(null);
    try {
      this.manage(await firstValueFrom(call()));
      this.message.set(this.i18n.t('admin.saved'));
      await this.loadStaff();
    } catch (error) {
      this.error.set(this.i18n.t(errorKey(problemCode(error))));
    } finally {
      this.busy.set(false);
    }
  }

  private async load(): Promise<void> {
    try {
      const [staff, agencies] = await Promise.all([firstValueFrom(this.api.staff()), firstValueFrom(this.api.agencies())]);
      this.staff.set(staff);
      this.agencies.set(agencies);
      this.status.set('ready');
    } catch {
      this.status.set('error');
    }
  }

  private async loadStaff(): Promise<void> {
    try {
      this.staff.set(await firstValueFrom(this.api.staff()));
    } catch {
      // The list refreshes the next time the page opens.
    }
  }
}
