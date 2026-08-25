import { Component, ElementRef, HostListener, OnInit, ViewChild } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ReactiveFormsModule, FormBuilder, FormGroup, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { ApiService, ApiError, EventWithCount } from '../../services/api.service';
import { RsvpStorageService, RsvpRecord } from '../../services/rsvp-storage.service';
import { fuzzyScore } from '../../utils/fuzzy';

/** Everything the RSVP form on a single card needs to know about itself. */
interface RsvpFormState {
  form: FormGroup;
  isOpen: boolean;
  isSubmitting: boolean;
  successMessage: string | null;
  errorMessage: string | null;
}

@Component({
  selector: 'app-events',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './events.component.html',
  styleUrls: ['./events.component.css']
})
export class EventsComponent implements OnInit {

  events: EventWithCount[] = [];
  /** What the list actually renders: `events` after the search filter. */
  visibleEvents: EventWithCount[] = [];
  searchTerm = '';
  isLoading = true;
  error: string | null = null;

  // Form state lives per event id rather than on the event objects, so a
  // refresh of the list never wipes out what the fan has typed.
  private rsvpStates = new Map<number, RsvpFormState>();

  @ViewChild('searchInput') private searchInput?: ElementRef<HTMLInputElement>;

  constructor(
    private api: ApiService,
    private fb: FormBuilder,
    private storage: RsvpStorageService
  ) {}

  ngOnInit(): void {
    this.loadEvents();
  }

  // ─── Type-to-search ──────────────────────────────────────────────────────

  /**
   * Typing anywhere on the page goes to the search box — the list is the only
   * thing here worth typing at, so there is nothing to steal focus from.
   */
  @HostListener('document:keydown', ['$event'])
  onDocumentKeydown(event: KeyboardEvent): void {
    const typingElsewhere = this.isTypingInAField(event.target);

    if (event.key === 'Escape') {
      if (!typingElsewhere || event.target === this.searchInput?.nativeElement) {
        this.clearSearch();
      }
      return;
    }

    // Leave shortcuts, navigation keys and other fields alone.
    if (event.ctrlKey || event.metaKey || event.altKey) {
      return;
    }
    if (event.key.length !== 1 || typingElsewhere) {
      return;
    }
    // Space still scrolls the page unless a search is already under way.
    if (event.key === ' ' && this.searchTerm.length === 0) {
      return;
    }

    const input = this.searchInput?.nativeElement;
    if (!input) {
      return;
    }

    event.preventDefault();
    input.focus();
    this.onSearch(this.searchTerm + event.key);
  }

  private isTypingInAField(target: EventTarget | null): boolean {
    const element = target as HTMLElement | null;
    if (!element) {
      return false;
    }

    return element.tagName === 'INPUT'
      || element.tagName === 'TEXTAREA'
      || element.tagName === 'SELECT'
      || element.isContentEditable;
  }

  // ─── Remembered signups ──────────────────────────────────────────────────

  /** Everyone this browser has put on the list for an event, oldest first. */
  confirmationsFor(eventId: number): RsvpRecord[] {
    return this.storage.recordsFor(eventId);
  }

  hasConfirmations(eventId: number): boolean {
    return this.confirmationsFor(eventId).length > 0;
  }

  /** Opens an empty form so a companion can be added to the same event. */
  addSomeoneElse(eventId: number): void {
    this.openRsvpForm(eventId);
  }


  loadEvents(): void {
    this.isLoading = true;
    this.error = null;

    this.api.getEvents().subscribe({
      next: (events) => {
        this.events = events;
        this.applySearch();
        this.isLoading = false;
      },
      error: (err: HttpErrorResponse) => {
        this.error = this.messageFor(err, 'Could not load events. Please try again.');
        this.isLoading = false;
      }
    });
  }

  // ─── Search ──────────────────────────────────────────────────────────────

  // A name match is worth more than the same match buried in a description.
  private static readonly NAME_WEIGHT = 2;

  onSearch(term: string): void {
    this.searchTerm = term;
    this.applySearch();
  }

  clearSearch(): void {
    this.onSearch('');
  }

  /**
   * Filters and re-ranks the list. Recomputed on each keystroke rather than in
   * a getter, so change detection is not re-running the scorer continuously.
   */
  private applySearch(): void {
    if (this.searchTerm.trim().length === 0) {
      // No query: keep the order the API sent, which is by date.
      this.visibleEvents = [...this.events];
      return;
    }

    const matches: { event: EventWithCount; score: number }[] = [];

    for (const event of this.events) {
      const nameScore = fuzzyScore(this.searchTerm, event.name);
      const descriptionScore = event.description
        ? fuzzyScore(this.searchTerm, event.description)
        : null;

      if (nameScore === null && descriptionScore === null) {
        continue;
      }

      matches.push({
        event,
        score: Math.max(
          nameScore === null ? -Infinity : nameScore * EventsComponent.NAME_WEIGHT,
          descriptionScore ?? -Infinity
        )
      });
    }

    matches.sort((a, b) => b.score - a.score);
    this.visibleEvents = matches.map((match) => match.event);
  }

  // ─── Per-card state ──────────────────────────────────────────────────────

  /** Lazily creates the form state for a card the first time it is rendered. */
  stateFor(eventId: number): RsvpFormState {
    let state = this.rsvpStates.get(eventId);

    if (!state) {
      state = {
        form: this.fb.nonNullable.group({
          // Mirrors the server-side rules so the fan sees problems before a round trip.
          fanName: ['', [Validators.required, Validators.maxLength(200)]],
          email: ['', [Validators.required, Validators.email, Validators.maxLength(320)]]
        }),
        isOpen: false,
        isSubmitting: false,
        successMessage: null,
        errorMessage: null
      };
      this.rsvpStates.set(eventId, state);
    }

    return state;
  }

  isSoldOut(event: EventWithCount): boolean {
    return event.spotsRemaining <= 0;
  }

  // Capacity is drawn as a row of ticks — a tally on the door frame rather
  // than a percentage bar. Fixed-length and stable so change detection has
  // nothing to re-allocate.
  readonly ticks: readonly number[] = Array.from({ length: 40 }, (_, i) => i);

  /** How many ticks are struck through for this event. */
  filledTicks(event: EventWithCount): number {
    if (event.maxCapacity <= 0) {
      return this.ticks.length;
    }

    const exact = (event.rsvpCount / event.maxCapacity) * this.ticks.length;

    // One real signup always shows, and a nearly-full event always keeps a
    // visible gap — only a sold-out event fills the whole row.
    if (event.rsvpCount > 0 && exact < 1) {
      return 1;
    }
    if (event.spotsRemaining > 0 && exact >= this.ticks.length) {
      return this.ticks.length - 1;
    }

    return Math.round(exact);
  }

  openRsvpForm(eventId: number): void {
    const state = this.stateFor(eventId);
    state.isOpen = true;
    state.errorMessage = null;
    state.successMessage = null;
  }

  closeRsvpForm(eventId: number): void {
    this.stateFor(eventId).isOpen = false;
  }

  /** True while a field is invalid and the fan has actually interacted with it. */
  showFieldError(eventId: number, field: 'fanName' | 'email'): boolean {
    const control = this.stateFor(eventId).form.get(field);
    return !!control && control.invalid && (control.dirty || control.touched);
  }

  fieldError(eventId: number, field: 'fanName' | 'email'): string | null {
    const control = this.stateFor(eventId).form.get(field);
    if (!control || !control.errors) {
      return null;
    }

    if (control.errors['required']) {
      return field === 'fanName' ? 'Your name is required.' : 'An email address is required.';
    }
    if (control.errors['email']) {
      return 'That does not look like a valid email address.';
    }
    if (control.errors['maxlength']) {
      return 'That is too long.';
    }

    return 'Please check this field.';
  }

  // ─── Submitting ──────────────────────────────────────────────────────────

  submitRsvp(event: EventWithCount): void {
    const state = this.stateFor(event.eventId);

    if (state.isSubmitting) {
      return;
    }

    if (state.form.invalid) {
      // Surfaces the messages for fields the fan never touched.
      state.form.markAllAsTouched();
      return;
    }

    state.isSubmitting = true;
    state.errorMessage = null;
    state.successMessage = null;

    const { fanName, email } = state.form.getRawValue();

    this.api.createRsvp({ eventId: event.eventId, fanName, email }).subscribe({
      next: () => {
        const isFirst = !this.hasConfirmations(event.eventId);

        this.storage.add(event.eventId, {
          eventName: event.name,
          fanName,
          email,
          at: new Date().toISOString()
        });

        state.isSubmitting = false;
        state.isOpen = false;
        state.successMessage = isFirst
          ? `You're on the list. We'll see you at the door.`
          : `${fanName} is on the list too.`;
        state.form.reset();
        this.refreshCount(event);
      },
      error: (err: HttpErrorResponse) => {
        state.isSubmitting = false;
        state.errorMessage = this.messageFor(err, 'Could not submit your RSVP. Please try again.');
        // A 409 means someone else took the spot (or this email is already in),
        // so pull the fresh count instead of leaving a stale one on screen.
        if (err.status === 409) {
          this.refreshCount(event);
        }
      }
    });
  }

  /** Updates one card's tally without refetching the whole list. */
  private refreshCount(event: EventWithCount): void {
    this.api.getRsvpCount(event.eventId).subscribe({
      next: ({ count }) => {
        event.rsvpCount = count;
        event.spotsRemaining = Math.max(event.maxCapacity - count, 0);
      },
      // A failed refresh is not worth interrupting the fan over — the count is
      // cosmetic here, and the next load will correct it.
      error: () => {}
    });
  }

  // ─── Errors ──────────────────────────────────────────────────────────────

  /** Prefers the API's own message, falling back to something human. */
  private messageFor(err: HttpErrorResponse, fallback: string): string {
    if (err.status === 0) {
      return 'Could not reach the server. Is the API running?';
    }

    const body = err.error as ApiError | string | null;

    if (body && typeof body === 'object' && typeof body.message === 'string') {
      return body.message;
    }

    if (err.status === 400) {
      return 'Please check the details you entered.';
    }
    if (err.status === 404) {
      return 'That event no longer exists.';
    }

    return fallback;
  }
}
