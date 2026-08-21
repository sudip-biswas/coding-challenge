import { Routes } from '@angular/router';
import { EventsComponent } from './components/events/events.component';

export const routes: Routes = [
  { path: '', redirectTo: 'events', pathMatch: 'full' },
  { path: 'events', component: EventsComponent },
];
