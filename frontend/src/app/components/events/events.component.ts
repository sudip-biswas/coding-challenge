import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ReactiveFormsModule, FormBuilder, FormGroup } from '@angular/forms';
import { ApiService } from '../../services/api.service';

@Component({
  selector: 'app-events',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './events.component.html',
  styleUrls: ['./events.component.css']
})
export class EventsComponent implements OnInit {

  events: any[] = [];
  isLoading = true;
  error: string | null = null;

  // TODO: add any state you need for the RSVP form and submission feedback.
  // For example:
  //   activeRsvpEventId: number | null = null;
  //   rsvpForms: Map<number, FormGroup> = new Map();
  //   submitting: Map<number, boolean> = new Map();

  constructor(private api: ApiService, private fb: FormBuilder) {}

  ngOnInit(): void {
    // TODO: load events from the API on init
  }

  // TODO: implement any methods you need:
  //   openRsvpForm(eventId: number): void { ... }
  //   submitRsvp(eventId: number): void { ... }
}
