import { HttpInterceptorFn, HttpErrorResponse } from '@angular/common/http';
import { PLATFORM_ID, inject } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { catchError, finalize, throwError } from 'rxjs';
import { UiFeedbackService } from '../services/ui-feedback.service';

export const apiInterceptor: HttpInterceptorFn = (req, next) => {
  const ui = inject(UiFeedbackService);
  const platformId = inject(PLATFORM_ID);
  const token = isPlatformBrowser(platformId) ? localStorage.getItem('khelpdesk_token') : null;

  const authReq = token
    ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
    : req;

  ui.beginRequest();

  return next(authReq).pipe(
    catchError((err: HttpErrorResponse) => {
      if (err.status === 429) {
        ui.showToast('error', 'ERR_RATE_LIMIT');
      } else {
        const code = err.error?.errorCode || err.error?.code || 'ERR_INTERNAL';
        ui.showToast('error', code);
      }
      return throwError(() => err);
    }),
    finalize(() => ui.endRequest())
  );
};