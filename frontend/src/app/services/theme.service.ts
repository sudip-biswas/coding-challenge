import { Injectable, signal } from '@angular/core';

export type Theme = 'light' | 'dark';

/**
 * Follows the system by default. The first time someone uses the toggle their
 * choice is remembered and wins from then on — the CSS reads it from a
 * data-theme attribute on <html>.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private static readonly KEY = 'fanevents.theme.v1';

  private readonly systemPrefersDark = signal(false);
  private readonly choice = signal<Theme | null>(null);

  /** What the page is actually showing right now. */
  readonly theme = signal<Theme>('light');

  constructor() {
    const media = this.matchDark();

    this.systemPrefersDark.set(media?.matches ?? false);
    this.choice.set(this.readChoice());
    this.apply();

    // Only matters while no explicit choice has been made.
    media?.addEventListener('change', (event) => {
      this.systemPrefersDark.set(event.matches);
      this.apply();
    });
  }

  toggle(): void {
    const next: Theme = this.theme() === 'dark' ? 'light' : 'dark';
    this.choice.set(next);
    this.writeChoice(next);
    this.apply();
  }

  private apply(): void {
    const theme = this.choice() ?? (this.systemPrefersDark() ? 'dark' : 'light');
    this.theme.set(theme);

    // No attribute while following the system, so the media query stays in
    // charge and a system switch is picked up without a reload.
    if (this.choice()) {
      document.documentElement.setAttribute('data-theme', theme);
    } else {
      document.documentElement.removeAttribute('data-theme');
    }
  }

  private matchDark(): MediaQueryList | null {
    try {
      return window.matchMedia('(prefers-color-scheme: dark)');
    } catch {
      return null;
    }
  }

  private readChoice(): Theme | null {
    try {
      const stored = localStorage.getItem(ThemeService.KEY);
      return stored === 'light' || stored === 'dark' ? stored : null;
    } catch {
      return null;
    }
  }

  private writeChoice(theme: Theme): void {
    try {
      localStorage.setItem(ThemeService.KEY, theme);
    } catch {
      // Storage denied: the choice still applies for this visit.
    }
  }
}
