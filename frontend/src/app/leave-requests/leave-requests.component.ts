import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpErrorResponse, HttpStatusCode } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { finalize } from 'rxjs';
import {
  LEAVE_STATUS_LABELS,
  LEAVE_TYPE_LABELS,
  LeaveRequest,
  LeaveStatus
} from '../models/leave-request.model';
import { LeaveRequestsService } from '../services/leave-requests.service';
import { toErrorMessage } from '../services/http-error';
import { LeaveRequestFormComponent } from './leave-request-form/leave-request-form.component';

@Component({
  selector: 'app-leave-requests',
  standalone: true,
  imports: [CommonModule, LeaveRequestFormComponent],
  templateUrl: './leave-requests.component.html',
  styleUrls: ['./leave-requests.component.css']
})
export class LeaveRequestsComponent implements OnInit {
  private readonly service = inject(LeaveRequestsService);
  private readonly destroyRef = inject(DestroyRef);

  readonly requests = signal<LeaveRequest[]>([]);
  readonly loading = signal(false);
  readonly loadError = signal<string | null>(null);

  // Approve state per row, so approving one request does not block the others.
  readonly approvingIds = signal<ReadonlySet<number>>(new Set());
  readonly rowErrors = signal<Readonly<Record<number, string>>>({});
  readonly notice = signal<string | null>(null);

  readonly typeLabels = LEAVE_TYPE_LABELS;
  readonly statusLabels = LEAVE_STATUS_LABELS;
  readonly LeaveStatus = LeaveStatus;

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.loadError.set(null);

    this.service.getAll()
      .pipe(
        finalize(() => this.loading.set(false)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({
        next: (requests) => this.requests.set(requests),
        error: (error) => this.loadError.set(toErrorMessage(error))
      });
  }

  // A new request from the form: add it locally, in the API's order (newest start date first), without a reload.
  onCreated(request: LeaveRequest): void {
    this.requests.update((list) =>
      [...list, request].sort((a, b) => b.startDate.localeCompare(a.startDate)));
    this.notice.set(`Request #${request.id} submitted.`);
  }

  approve(request: LeaveRequest): void {
    const id = request.id;
    if (this.approvingIds().has(id)) return;

    this.approvingIds.update((ids) => new Set(ids).add(id));
    this.setRowError(id, null);
    this.notice.set(null);

    this.service.approve(id)
      .pipe(
        finalize(() => this.approvingIds.update((ids) => {
          const next = new Set(ids);
          next.delete(id);
          return next;
        })),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({
        // Replace only this row with the server's answer; no reload of the whole list.
        next: (updated) => {
          this.requests.update((list) => list.map((r) =>
            r.id === id ? { ...updated, employee: updated.employee ?? r.employee } : r));
          this.notice.set(`Request #${id} approved.`);
        },
        error: (error: unknown) => {
          this.setRowError(id, toErrorMessage(error));
          // 409: someone else already handled it, so the local row is stale. Sync the list.
          if (error instanceof HttpErrorResponse && error.status === HttpStatusCode.Conflict) {
            this.syncList();
          }
        }
      });
  }

  // Reloads the list in the background, without the full-page loading state.
  private syncList(): void {
    this.service.getAll()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: (requests) => this.requests.set(requests) });
  }

  private setRowError(id: number, message: string | null): void {
    this.rowErrors.update((errors) => {
      const next = { ...errors };
      if (message) next[id] = message;
      else delete next[id];
      return next;
    });
  }

  trackById(_: number, request: LeaveRequest): number {
    return request.id;
  }
}
