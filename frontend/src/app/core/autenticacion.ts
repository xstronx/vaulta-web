import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { Sesion } from './sesion';

/**
 * Agrega el token a las peticiones a /api. Si la API responde 401 fuera de login/registro,
 * la sesión venció o el token no es válido: se cierra y se vuelve al login.
 */
export const interceptorAutenticacion: HttpInterceptorFn = (peticion, siguiente) => {
  const sesion = inject(Sesion);
  const router = inject(Router);
  const esApi = peticion.url.startsWith('/api/');
  const esAuth = peticion.url.startsWith('/api/auth/login') || peticion.url.startsWith('/api/auth/registro');

  const token = esApi && !esAuth ? sesion.token() : null;
  const conToken = token ? peticion.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : peticion;

  return siguiente(conToken).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse && error.status === 401 && esApi && !esAuth) {
        sesion.cerrar();
        void router.navigate(['/login'], { queryParams: { vencida: 1, volver: router.url } });
      }
      return throwError(() => error);
    }),
  );
};

/** Páginas que exigen sesión. */
export const requiereSesion: CanActivateFn = (_ruta, estado) => {
  if (inject(Sesion).estaActiva()) return true;
  return inject(Router).createUrlTree(['/login'], { queryParams: { volver: estado.url } });
};

/** Login y registro: si ya hay sesión, al dashboard. */
export const soloInvitados: CanActivateFn = () => {
  if (!inject(Sesion).estaActiva()) return true;
  return inject(Router).createUrlTree(['/']);
};
