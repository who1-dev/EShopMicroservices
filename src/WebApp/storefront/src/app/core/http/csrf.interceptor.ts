import { HttpInterceptorFn } from '@angular/common/http';

// Adds X-CSRF: 1 to calls to our own origin (relative URLs) only. Never send it to third parties.
// The gateway rejects cookie-authenticated API calls without it (400), and a cross-site page
// can't add a custom header without a CORS preflight, which the gateway never allows.
export const csrfInterceptor: HttpInterceptorFn = (req, next) =>
  req.url.startsWith('/')
    ? next(req.clone({ setHeaders: { 'X-CSRF': '1' } }))
    : next(req);
