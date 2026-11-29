import { ChangeDetectionStrategy, Component, inject, input, output } from '@angular/core';
import { fromGregorian } from '../../core/calendar/ethiopian-date';
import { FormDefinition, FormField, FormValues, isRequired, localized } from '../../core/forms/form-model';
import { I18nService } from '../../core/i18n/i18n.service';

/** Draws a service's form from its definition. It holds no state of its own: the page owns the values and hears about each change. */
@Component({
  selector: 'app-application-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="form">
      @for (field of form().fields; track field.key) {
        <div class="field">
          @if (field.type === 'boolean') {
            <label class="checkbox" [for]="id(field)">
              <input
                type="checkbox"
                [id]="id(field)"
                [checked]="values()[field.key] === true"
                [disabled]="disabled()"
                [attr.aria-describedby]="describedBy(field)"
                (change)="valueChange.emit({ key: field.key, value: $any($event.target).checked })"
              />
              {{ label(field) }}
            </label>
          } @else {
            <label [for]="id(field)">
              {{ label(field) }}
              @if (needed(field)) {
                <span class="required">({{ i18n.t('forms.required') }})</span>
              }
            </label>
          }

          @if (hint(field); as hintText) {
            <p class="hint" [id]="id(field) + '-hint'">{{ hintText }}</p>
          }

          @switch (field.type) {
            @case ('text') {
              <input
                type="text"
                [id]="id(field)"
                [maxLength]="field.maxLength"
                [value]="text(field)"
                [disabled]="disabled()"
                [attr.aria-required]="needed(field)"
                [attr.aria-invalid]="invalid(field)"
                [attr.aria-describedby]="describedBy(field)"
                (input)="valueChange.emit({ key: field.key, value: $any($event.target).value })"
              />
            }
            @case ('longtext') {
              <textarea
                rows="5"
                [id]="id(field)"
                [maxLength]="field.maxLength"
                [value]="text(field)"
                [disabled]="disabled()"
                [attr.aria-required]="needed(field)"
                [attr.aria-invalid]="invalid(field)"
                [attr.aria-describedby]="describedBy(field)"
                (input)="valueChange.emit({ key: field.key, value: $any($event.target).value })"
              ></textarea>
            }
            @case ('number') {
              <input
                type="number"
                step="any"
                [id]="id(field)"
                [attr.min]="field.min"
                [attr.max]="field.max"
                [value]="text(field)"
                [disabled]="disabled()"
                [attr.aria-required]="needed(field)"
                [attr.aria-invalid]="invalid(field)"
                [attr.aria-describedby]="describedBy(field)"
                (input)="valueChange.emit({ key: field.key, value: number($any($event.target).value) })"
              />
            }
            @case ('date') {
              <input
                type="date"
                [id]="id(field)"
                [value]="text(field)"
                [disabled]="disabled()"
                [attr.aria-required]="needed(field)"
                [attr.aria-invalid]="invalid(field)"
                [attr.aria-describedby]="describedBy(field)"
                (input)="valueChange.emit({ key: field.key, value: $any($event.target).value })"
              />
              @if (ethiopian(field); as converted) {
                <p class="hint">{{ i18n.t('forms.ethiopianDate') }}: {{ converted }}</p>
              }
            }
            @case ('choice') {
              <select
                [id]="id(field)"
                [disabled]="disabled()"
                [attr.aria-required]="needed(field)"
                [attr.aria-invalid]="invalid(field)"
                [attr.aria-describedby]="describedBy(field)"
                (change)="valueChange.emit({ key: field.key, value: $any($event.target).value })"
              >
                <option value="" [selected]="!text(field)">{{ i18n.t('forms.choose') }}</option>
                @for (option of field.options ?? []; track option.value) {
                  <option [value]="option.value" [selected]="text(field) === option.value">
                    {{ localize(option.label) }}
                  </option>
                }
              </select>
            }
          }

          @if (errorText(field); as message) {
            <p class="field-error" role="alert" [id]="id(field) + '-error'">{{ message }}</p>
          }
        </div>
      }
    </div>
  `,
})
export class ApplicationFormComponent {
  protected readonly i18n = inject(I18nService);

  readonly form = input.required<FormDefinition>();
  readonly values = input.required<FormValues>();

  /** Problems the server reported, as field key to reason code. */
  readonly errors = input<Record<string, string>>({});
  readonly disabled = input(false);

  readonly valueChange = output<{ key: string; value: unknown }>();

  protected id(field: FormField): string {
    return `field-${field.key}`;
  }

  protected label(field: FormField): string {
    return localized(field.label, this.i18n.lang());
  }

  protected localize(text: { en: string; am: string; om: string }): string {
    return localized(text, this.i18n.lang());
  }

  protected hint(field: FormField): string | null {
    return field.hint ? localized(field.hint, this.i18n.lang()) : null;
  }

  protected needed(field: FormField): boolean {
    return isRequired(field, this.values());
  }

  protected text(field: FormField): string {
    const value = this.values()[field.key];
    return value === undefined || value === null ? '' : String(value);
  }

  protected number(raw: string): number | undefined {
    return raw.trim() === '' ? undefined : Number(raw);
  }

  protected invalid(field: FormField): boolean | null {
    return this.errors()[field.key] ? true : null;
  }

  protected describedBy(field: FormField): string | null {
    const parts = [this.hint(field) ? `${this.id(field)}-hint` : '', this.errors()[field.key] ? `${this.id(field)}-error` : ''].filter(Boolean);
    return parts.length > 0 ? parts.join(' ') : null;
  }

  /** The same date in the Ethiopian calendar, shown under a date field. */
  protected ethiopian(field: FormField): string | null {
    const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(this.text(field));
    if (!match) {
      return null;
    }
    try {
      const e = fromGregorian(Number(match[1]), Number(match[2]), Number(match[3]));
      return `${e.day} ${this.i18n.t('calendar.month.' + e.month)} ${e.year} ${this.i18n.t('calendar.era')}`;
    } catch {
      return null;
    }
  }

  protected errorText(field: FormField): string | null {
    const code = this.errors()[field.key];
    if (!code) {
      return null;
    }
    const key = `forms.error.${code}`;
    const base = this.i18n.t(key);
    const message = base === key ? this.i18n.t('forms.error.invalid_type') : base;
    switch (code) {
      case 'too_long':
        return `${message} ${field.maxLength}`;
      case 'below_min':
        return `${message} ${field.min}`;
      case 'above_max':
        return `${message} ${field.max}`;
      default:
        return message;
    }
  }
}
