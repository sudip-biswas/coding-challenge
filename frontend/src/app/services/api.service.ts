import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

const API_BASE = 'http://localhost:5000/api';

// TODO: replace 'any' with typed interfaces that match your API responses.
// Example:
//   export interface Event { eventId: number; name: string; ... }
//   export interface RsvpRequest { eventId: number; fanName: string; email: string; }

@Injectable({ providedIn: 'root' })
export class ApiService {
  constructor(private http: HttpClient) {}

  /** GET /api/events — returns all events with RSVP counts. */
  getEvents(): Observable<any[]> {
    return this.http.get<any[]>(`${API_BASE}/events`);
  }

  /** GET /api/events/:id/rsvps — returns RSVPs for one event. */
  getEventRsvps(eventId: number): Observable<any[]> {
    return this.http.get<any[]>(`${API_BASE}/events/${eventId}/rsvps`);
  }

  /** POST /api/rsvp — submits a new RSVP. */
  createRsvp(payload: { eventId: number; fanName: string; email: string }): Observable<any> {
    return this.http.post(`${API_BASE}/rsvp`, payload, { observe: 'response' });
  }

  // Add any additional API calls you need here.
}
