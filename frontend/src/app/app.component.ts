import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet],
  template: `
    <div class="app-shell">
      <header class="app-header">
        <h1>🎵 Fan Events</h1>
      </header>
      <main class="app-main">
        <router-outlet />
      </main>
    </div>
  `,
  styles: [`
    .app-shell { max-width: 960px; margin: 0 auto; padding: 0 16px; }
    .app-header {
      padding: 24px 0 20px;
      border-bottom: 1px solid #e2e8f0;
      margin-bottom: 32px;
    }
    h1 { font-size: 22px; font-weight: 700; color: #0f172a; }
    .app-main { padding-bottom: 48px; }
  `]
})
export class AppComponent {}
