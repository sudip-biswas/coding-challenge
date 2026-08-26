import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ReactiveFormsModule, FormBuilder, FormGroup, Validators } from '@angular/forms';
import { ApiService, EventWithCount } from '../../services/api.service';

@Component({
  selector: 'app-events',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './events.component.html',
  styleUrls: ['./events.component.css']
})
export class EventsComponent implements OnInit {
  events: EventWithCount[] = [];
  isLoading = true;
  error: string | null = null;
  search = '';

  rsvpForms = new Map<number, FormGroup>();
  submitting = new Set<number>();
  succeeded = new Set<number>();
  formErrors = new Map<number, string>();

  constructor(private api: ApiService, private fb: FormBuilder) {}

  ngOnInit(): void {
    this.loadEvents();
  }

  get filteredEvents(): EventWithCount[] {
    const q = this.search.trim().toLowerCase();
    if (!q) return this.events;
    return this.events.filter(e => e.name.toLowerCase().includes(q));
  }

  onSearch(event: Event): void {
    this.search = (event.target as HTMLInputElement).value;
  }

  formFor(eventId: number): FormGroup {
    return this.rsvpForms.get(eventId)!;
  }

  isSubmitting(eventId: number): boolean {
    return this.submitting.has(eventId);
  }

  isSuccess(eventId: number): boolean {
    return this.succeeded.has(eventId);
  }

  errorFor(eventId: number): string | undefined {
    return this.formErrors.get(eventId);
  }

  submitRsvp(event: EventWithCount): void {
    const form = this.rsvpForms.get(event.eventId);
    if (!form) return;

    form.markAllAsTouched();
    this.formErrors.delete(event.eventId);

    if (form.invalid) {
      this.formErrors.set(event.eventId, 'Please enter a name and a valid email address.');
      return;
    }

    this.submitting.add(event.eventId);

    this.api.createRsvp({
      eventId: event.eventId,
      fanName: form.value.fanName.trim(),
      email: form.value.email.trim()
    }).subscribe({
      next: () => {
        this.submitting.delete(event.eventId);
        this.succeeded.add(event.eventId);
        this.loadEvents(false);
      },
      error: (err: HttpErrorResponse) => {
        this.submitting.delete(event.eventId);
        this.formErrors.set(event.eventId, this.apiErrorMessage(err));
      }
    });
  }

  private loadEvents(showPageSpinner = true): void {
    if (showPageSpinner) this.isLoading = true;

    this.api.getEvents().subscribe({
      next: (events) => {
        this.events = events;
        for (const evt of events) {
          if (!this.rsvpForms.has(evt.eventId)) {
            this.rsvpForms.set(evt.eventId, this.fb.group({
              fanName: ['', Validators.required],
              email: ['', [Validators.required, Validators.email]]
            }));
          }
        }
        this.isLoading = false;
        this.error = null;
      },
      error: () => {
        this.isLoading = false;
        this.error = 'Could not load events. Is the API running on http://localhost:5000?';
      }
    });
  }

  private apiErrorMessage(err: HttpErrorResponse): string {
    const body = err.error;
    if (body && typeof body === 'object' && typeof body.message === 'string') {
      return body.message;
    }
    if (body?.errors) {
      const first = Object.values(body.errors).flat()[0];
      if (typeof first === 'string') return first;
    }
    if (err.status === 409) return 'This event is full.';
    if (err.status === 400) return 'Please check your name and email.';
    return 'Something went wrong. Please try again.';
  }
}
