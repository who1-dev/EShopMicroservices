import {
  HttpErrorResponse,
  HttpInterceptorFn,
  HttpRequest,
  HttpStatusCode,
} from '@angular/common/http';
import { catchError, throwError } from 'rxjs';
import { ApiError } from './api-error';

// Turns every failed HTTP call into an ApiError so callers get one consistent error type.
export const apiErrorInterceptor: HttpInterceptorFn = (req, next) =>
  next(req).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse)) {
        return throwError(() => error);
      }

      const apiError = ApiError.from(error);
      handleError(req, apiError);
      return throwError(() => apiError);
    }),
  );

// Covers the status codes the backend can produce: CustomExceptionHandler (400/404/409/500),
// the services' authorization (401/403) and the YARP gateway (401/429/502/503/504).
function handleError(req: HttpRequest<unknown>, error: ApiError): void {
  const context = `[${req.method} ${req.urlWithParams}] ${error.status}`;

  switch (error.status) {
    // 0: Network failure, CORS rejection, or the gateway is down.
    case 0:
      console.error(`${context} Network error`, error);
      break;

    // 400: ValidationException or BadRequestException.
    case HttpStatusCode.BadRequest:
      if (error.validationErrors.length > 0) {
        console.warn(`${context} Validation failed`, error.validationErrors);
      } else {
        console.warn(`${context} Bad request`, error);
      }
      break;

    // 401: No session (gateway) or invalid token (service).
    case HttpStatusCode.Unauthorized:
      console.warn(`${context} Not logged in`, error);
      break;

    // 403: Logged in but not allowed (e.g. non-admin calling an admin endpoint).
    case HttpStatusCode.Forbidden:
      console.warn(`${context} Forbidden`, error);
      break;

    // 404: NotFoundException.
    case HttpStatusCode.NotFound:
      console.warn(`${context} Not found`, error);
      break;

    // 409: ConflictException (e.g. basket prices changed before checkout).
    case HttpStatusCode.Conflict:
      console.warn(`${context} Conflict`, error);
      break;

    // 429: Gateway rate limiter.
    case HttpStatusCode.TooManyRequests:
      console.warn(`${context} Too many requests`, error);
      break;

    // 500: InternalServerException or any unhandled exception.
    case HttpStatusCode.InternalServerError:
      console.error(`${context} Internal server error`, error);
      break;

    // 502: Gateway could not reach the downstream service.
    case HttpStatusCode.BadGateway:
      console.error(`${context} Bad gateway`, error);
      break;

    // 503: Service unavailable.
    case HttpStatusCode.ServiceUnavailable:
      console.error(`${context} Service unavailable`, error);
      break;

    // 504: Downstream service did not respond in time.
    case HttpStatusCode.GatewayTimeout:
      console.error(`${context} Gateway timeout`, error);
      break;

    // Any other status.
    default:
      console.error(`${context} Unexpected error`, error);
      break;
  }
}
