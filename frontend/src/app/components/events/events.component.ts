import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule, ReactiveFormsModule, FormBuilder, FormGroup, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { ApiService, EventWithCount } from '../../services/api.service';

interface RsvpCardState {
  form: FormGroup;
  submitting: boolean;
  success: boolean;
  error: string | null;
}

@Component({
  selector: 'app-events',
  standalone: true,
  imports: [CommonModule, FormsModule, ReactiveFormsModule],
  templateUrl: './events.component.html',
  styleUrls: ['./events.component.css']
})
export class EventsComponent implements OnInit {

  events: EventWithCount[] = [];
  isLoading = true;
  error: string | null = null;
  searchTerm = '';

  private rsvpStates = new Map<number, RsvpCardState>();

  constructor(private api: ApiService, private fb: FormBuilder) {}

  ngOnInit(): void {
    this.api.getEvents().subscribe({
      next: events => {
        this.events = events;
        for (const event of events) {
          this.rsvpStates.set(event.eventId, {
            form: this.fb.group({
              fanName: ['', Validators.required],
              email: ['', [Validators.required, Validators.email]]
            }),
            submitting: false,
            success: false,
            error: null
          });
        }
        this.isLoading = false;
      },
      error: () => {
        this.error = 'Failed to load events. Is the API running on http://localhost:5000?';
        this.isLoading = false;
      }
    });
  }

  get filteredEvents(): EventWithCount[] {
    const term = this.searchTerm.trim().toLowerCase();
    if (!term) return this.events;
    return this.events.filter(event => event.name.toLowerCase().includes(term));
  }

  state(eventId: number): RsvpCardState {
    return this.rsvpStates.get(eventId)!;
  }

  submitRsvp(event: EventWithCount): void {
    const state = this.state(event.eventId);
    if (state.form.invalid) {
      state.form.markAllAsTouched();
      return;
    }

    state.submitting = true;
    state.error = null;
    const { fanName, email } = state.form.value;

    this.api.createRsvp({ eventId: event.eventId, fanName, email }).subscribe({
      next: () => {
        state.submitting = false;
        state.success = true;
        event.rsvpCount++;
        event.spotsRemaining--;
      },
      error: (err: HttpErrorResponse) => {
        state.submitting = false;
        state.error = err.error?.error ?? 'Something went wrong. Please try again.';
      }
    });
  }
}
