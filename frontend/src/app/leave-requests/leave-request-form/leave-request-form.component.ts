import { Component, DestroyRef, EventEmitter, OnInit, Output, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { finalize } from 'rxjs';
import { Employee, LEAVE_TYPE_LABELS, LeaveRequest, LeaveType } from '../../models/leave-request.model';
import { EmployeesService } from '../../services/employees.service';
import { LeaveRequestsService } from '../../services/leave-requests.service';
import { toErrorMessage } from '../../services/http-error';

const MS_PER_DAY = 24 * 60 * 60 * 1000;

// Start must not be after end. Dates are 'YYYY-MM-DD', so string order is date order.
// The same day is allowed (a one-day request), as in the API.
function dateRangeValidator(group: AbstractControl): ValidationErrors | null {
  const start: string = group.get('startDate')?.value;
  const end: string = group.get('endDate')?.value;
  return start && end && end < start ? { dateRange: true } : null;
}

@Component({
  selector: 'app-leave-request-form',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './leave-request-form.component.html',
  styleUrls: ['./leave-request-form.component.css']
})
export class LeaveRequestFormComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly leaveRequests = inject(LeaveRequestsService);
  private readonly employeesService = inject(EmployeesService);
  private readonly destroyRef = inject(DestroyRef);

  @Output() readonly created = new EventEmitter<LeaveRequest>();

  readonly employees = signal<Employee[]>([]);
  readonly submitting = signal(false);
  readonly serverError = signal<string | null>(null);

  readonly leaveTypes = Object.entries(LEAVE_TYPE_LABELS)
    .map(([value, label]) => ({ value: Number(value) as LeaveType, label }));

  // No default type: choosing one is required, so it must be an explicit choice.
  readonly form = this.fb.group({
    employeeId: this.fb.control<number | null>(null, Validators.required),
    type: this.fb.control<LeaveType | null>(null, Validators.required),
    startDate: this.fb.nonNullable.control('', Validators.required),
    endDate: this.fb.nonNullable.control('', Validators.required)
  }, { validators: dateRangeValidator });

  ngOnInit(): void {
    this.employeesService.getAll()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (employees) => this.employees.set(employees),
        error: (error) => this.serverError.set(`Could not load employees. ${toErrorMessage(error)}`)
      });
  }

  // Calculated from the dates, never typed in, so it cannot be negative.
  // Shown only for a valid range.
  get days(): number | null {
    const { startDate, endDate } = this.form.getRawValue();
    if (!startDate || !endDate || endDate < startDate) return null;
    return Math.round((Date.parse(endDate) - Date.parse(startDate)) / MS_PER_DAY) + 1;
  }

  get showDateRangeError(): boolean {
    const { startDate, endDate } = this.form.controls;
    return this.form.hasError('dateRange') && (startDate.touched || endDate.touched);
  }

  isInvalid(name: keyof typeof this.form.controls): boolean {
    const control = this.form.controls[name];
    return control.invalid && control.touched;
  }

  submit(): void {
    if (this.submitting()) return;

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const { employeeId, type, startDate, endDate } = this.form.getRawValue();
    this.submitting.set(true);
    this.serverError.set(null);

    this.leaveRequests.create({ employeeId: employeeId!, type: type!, startDate, endDate })
      .pipe(
        finalize(() => this.submitting.set(false)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({
        next: (request) => {
          this.created.emit({
            ...request,
            employee: request.employee ?? this.employees().find((e) => e.id === request.employeeId)
          });
          this.form.reset();
        },
        error: (error) => this.serverError.set(toErrorMessage(error))
      });
  }
}
