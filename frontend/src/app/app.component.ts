import { Component, HostListener, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { DatePipe } from '@angular/common';
import { RsvpStorageService } from './services/rsvp-storage.service';
import { ThemeService } from './services/theme.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, DatePipe],
  template: `
    <div class="app-shell">
      <header class="app-header">

        <div class="top-bar">
          <div class="my-rsvps">
            <button
              type="button"
              class="chip"
              [class.active]="panelOpen"
              [attr.aria-expanded]="panelOpen"
              aria-controls="my-rsvps-panel"
              (click)="panelOpen = !panelOpen">
              My RSVPs
              @if (storage.total() > 0) {
                <span class="chip-count">{{ storage.total() }}</span>
              }
            </button>

            @if (panelOpen) {
              <div id="my-rsvps-panel" class="panel">
                @if (storage.groups().length === 0) {
                  <p class="panel-empty">
                    Nothing yet. Add yourself to a list and it will show up here.
                  </p>
                } @else {
                  @for (group of storage.groups(); track group.eventId) {
                    <div class="panel-group">
                      <p class="panel-event">{{ group.eventName }}</p>
                      <ul class="panel-names">
                        @for (record of group.records; track $index) {
                          <li>
                            <span class="panel-person">
                              <span class="panel-name">{{ record.fanName }}</span>
                              @if (record.email) {
                                <span class="panel-email">{{ record.email }}</span>
                              }
                            </span>
                            @if (record.at) {
                              <span class="panel-when">{{ record.at | date:'d MMM' }}</span>
                            }
                          </li>
                        }
                      </ul>
                    </div>
                  }

                  <button type="button" class="panel-clear" (click)="clearAll()">
                    Clear all from this device
                  </button>
                }
              </div>
            }
          </div>

          <button
            type="button"
            class="theme-toggle"
            [class.dark]="theme.theme() === 'dark'"
            [attr.aria-label]="theme.theme() === 'dark' ? 'Switch to light theme' : 'Switch to dark theme'"
            [title]="theme.theme() === 'dark' ? 'Switch to light theme' : 'Switch to dark theme'"
            (click)="theme.toggle()">
            <svg class="theme-icon" viewBox="0 0 24 24" aria-hidden="true">
              <mask id="crescent">
                <rect x="0" y="0" width="24" height="24" fill="white" />
                <circle class="bite" cx="12" cy="12" r="7" fill="black" />
              </mask>
              <circle class="orb" cx="12" cy="12" r="5.2" mask="url(#crescent)" />
              <g class="rays">
                <line x1="12" y1="1.6" x2="12" y2="4" />
                <line x1="12" y1="20" x2="12" y2="22.4" />
                <line x1="1.6" y1="12" x2="4" y2="12" />
                <line x1="20" y1="12" x2="22.4" y2="12" />
                <line x1="4.6" y1="4.6" x2="6.3" y2="6.3" />
                <line x1="17.7" y1="17.7" x2="19.4" y2="19.4" />
                <line x1="4.6" y1="19.4" x2="6.3" y2="17.7" />
                <line x1="17.7" y1="6.3" x2="19.4" y2="4.6" />
              </g>
            </svg>
          </button>
        </div>

        <p class="mono app-eyebrow">The door list</p>
        <h1>Fan Events</h1>
        <p class="app-tagline">Upcoming shows, and who is already on the list.</p>
      </header>

      <main class="app-main">
        <router-outlet />
      </main>
    </div>
  `,
  styles: [`
    .app-shell {
      max-width: var(--page-width);
      margin: 0 auto;
      padding: 0 20px;
    }

    .app-header {
      padding: 24px 0 28px;
      border-bottom: 1px solid var(--rule);
      margin-bottom: 28px;
    }

    .top-bar {
      display: flex;
      align-items: flex-start;
      justify-content: space-between;
      gap: 16px;
      margin-bottom: 32px;
    }

    .app-eyebrow {
      color: var(--muted);
      margin-bottom: 10px;
    }

    h1 {
      font-family: var(--display);
      font-size: clamp(2.75rem, 9vw, 4rem);
      font-weight: 800;
      line-height: 0.86;
      letter-spacing: -0.02em;
    }

    .app-tagline {
      margin-top: 12px;
      color: var(--muted);
      max-width: 42ch;
    }

    .app-main { padding-bottom: 72px; }

    /* ─── My RSVPs ─────────────────────────────────────────────────────── */

    .my-rsvps { position: relative; }

    .chip {
      display: inline-flex;
      align-items: center;
      gap: 8px;
      font-family: var(--mono);
      font-size: 0.68rem;
      font-weight: 500;
      letter-spacing: 0.09em;
      text-transform: uppercase;
      color: var(--muted);
      background: transparent;
      border: 1px solid var(--rule);
      border-radius: 999px;
      padding: 6px 12px;
      cursor: pointer;
      transition: color 0.18s ease, border-color 0.18s ease;
    }

    .chip:hover, .chip.active {
      color: var(--accent);
      border-color: var(--accent);
    }

    .chip-count {
      display: inline-grid;
      place-items: center;
      min-width: 18px;
      height: 18px;
      padding: 0 5px;
      border-radius: 999px;
      background: var(--accent);
      color: var(--card);
      font-size: 0.62rem;
      letter-spacing: 0;
    }

    .panel {
      position: absolute;
      top: calc(100% + 8px);
      left: 0;
      z-index: 10;
      width: min(320px, calc(100vw - 40px));
      background: var(--card);
      border: 1px solid var(--rule);
      border-radius: var(--radius);
      padding: 14px;
      box-shadow: 0 12px 32px rgb(0 0 0 / 12%);
      animation: panel-in 0.18s ease both;
    }

    @keyframes panel-in {
      from { opacity: 0; transform: translateY(-4px); }
      to { opacity: 1; transform: none; }
    }

    .panel-empty { color: var(--muted); font-size: 0.9rem; }

    .panel-group + .panel-group {
      margin-top: 12px;
      padding-top: 12px;
      border-top: 1px solid var(--rule);
    }

    .panel-event {
      font-family: var(--display);
      font-size: 1.35rem;
      font-weight: 700;
      line-height: 1.05;
    }

    .panel-names { list-style: none; margin-top: 6px; }

    .panel-names li {
      display: flex;
      justify-content: space-between;
      gap: 12px;
      font-family: var(--mono);
      font-size: 0.78rem;
      color: var(--ink);
      padding: 2px 0;
    }

    .panel-person { display: flex; flex-direction: column; }

    .panel-email { color: var(--muted); font-size: 0.72rem; }

    .panel-when { color: var(--muted); white-space: nowrap; }

    .panel-clear {
      margin-top: 14px;
      background: none;
      border: 0;
      padding: 0;
      font-family: var(--mono);
      font-size: 0.66rem;
      letter-spacing: 0.08em;
      text-transform: uppercase;
      color: var(--muted);
      cursor: pointer;
      text-decoration: underline;
      text-underline-offset: 3px;
    }

    .panel-clear:hover { color: var(--accent); }

    /* ─── Theme toggle ─────────────────────────────────────────────────── */

    .theme-toggle {
      display: grid;
      place-items: center;
      width: 34px;
      height: 34px;
      background: transparent;
      border: 1px solid var(--rule);
      border-radius: 999px;
      color: var(--muted);
      cursor: pointer;
      transition: color 0.18s ease, border-color 0.18s ease;
    }

    .theme-toggle:hover { color: var(--accent); border-color: var(--accent); }

    .theme-icon { width: 18px; height: 18px; overflow: visible; }

    .orb {
      fill: currentColor;
      transition: transform 0.45s cubic-bezier(0.4, 0, 0.2, 1);
      transform-origin: center;
    }

    /* The bite sits off-canvas as a sun; sliding it in carves the crescent. */
    .bite {
      transition: transform 0.45s cubic-bezier(0.4, 0, 0.2, 1);
      transform: translate(14px, -10px);
    }

    .rays {
      stroke: currentColor;
      stroke-width: 1.6;
      stroke-linecap: round;
      transform-origin: center;
      transition: transform 0.45s cubic-bezier(0.4, 0, 0.2, 1), opacity 0.3s ease;
    }

    .theme-toggle.dark .bite { transform: translate(6px, -6px); }
    .theme-toggle.dark .orb { transform: scale(1.15); }
    .theme-toggle.dark .rays { transform: scale(0.4) rotate(-45deg); opacity: 0; }

    @media (max-width: 520px) {
      .app-header { padding-top: 18px; }
      .top-bar { margin-bottom: 24px; }
    }
  `]
})
export class AppComponent {
  readonly storage = inject(RsvpStorageService);
  readonly theme = inject(ThemeService);

  panelOpen = false;

  @HostListener('document:keydown.escape')
  onEscape(): void {
    this.panelOpen = false;
  }

  clearAll(): void {
    this.storage.clearAll();
    this.panelOpen = false;
  }
}
