import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

const API_BASE = 'http://localhost:5000/api';

export interface EventWithCount {
  eventId: number;
  name: string;
  description: string | null;
  eventDate: string;
  maxCapacity: number;
  rsvpCount: number;
  spotsRemaining: number;
}

export interface Rsvp {
  rsvpId: number;
  eventId: number;
  fanName: string;
  email: string;
  createdAt: string;
}

export interface RsvpRequest {
  eventId: number;
  fanName: string;
  email: string;
}

@Injectable({ providedIn: 'root' })
export class ApiService {
  constructor(private http: HttpClient) {}

  /** GET /api/events — returns all events with RSVP counts. */
  getEvents(): Observable<EventWithCount[]> {
    return this.http.get<EventWithCount[]>(`${API_BASE}/events`);
  }

  /** GET /api/events/:id/rsvps — returns RSVPs for one event. */
  getEventRsvps(eventId: number): Observable<Rsvp[]> {
    return this.http.get<Rsvp[]>(`${API_BASE}/events/${eventId}/rsvps`);
  }

  /** POST /api/rsvp — submits a new RSVP. */
  createRsvp(payload: RsvpRequest): Observable<Rsvp> {
    return this.http.post<Rsvp>(`${API_BASE}/rsvp`, payload);
  }
}
