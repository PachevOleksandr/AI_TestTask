import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';

@Injectable({ providedIn: 'root' })
export class ApiClientService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = environment.apiBaseUrl.replace(/\/$/, '');

  get<TResponse>(path: string, params?: HttpParams): Observable<TResponse> {
    return this.http.get<TResponse>(this.url(path), { params });
  }

  post<TResponse, TRequest = unknown>(path: string, body: TRequest): Observable<TResponse> {
    return this.http.post<TResponse>(this.url(path), body);
  }

  postForm<TResponse>(path: string, body: FormData) {
    return this.http.post<TResponse>(this.url(path), body);
  }

  postFormWithProgress<TResponse>(path: string, body: FormData) {
    return this.http.post<TResponse>(this.url(path), body, {
      observe: 'events', reportUploadProgress: true,
    });
  }

  put<TResponse, TRequest = unknown>(path: string, body: TRequest) {
    return this.http.put<TResponse>(this.url(path), body);
  }

  delete(path: string) {
    return this.http.delete<void>(this.url(path));
  }

  getBlob(path: string) {
    return this.http.get(this.url(path), { responseType: 'blob' });
  }

  private url(path: string): string {
    return `${this.baseUrl}/${path.replace(/^\//, '')}`;
  }
}
