import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, provideRouter, Router, RouterStateSnapshot, UrlTree } from '@angular/router';
import { interceptorAutenticacion, requiereSesion, soloInvitados } from './autenticacion';
import { Sesion } from './sesion';

describe('autenticación', () => {
  let http: HttpClient;
  let control: HttpTestingController;
  let sesion: Sesion;
  let router: Router;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([interceptorAutenticacion])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    control = TestBed.inject(HttpTestingController);
    sesion = TestBed.inject(Sesion);
    router = TestBed.inject(Router);
  });

  afterEach(() => control.verify());

  function iniciarSesion(): void {
    sesion.iniciar({
      token: 'abc',
      expiraEn: new Date(Date.now() + 3_600_000).toISOString(),
      usuario: { id: 'u1', nombre: 'Ana', email: 'ana@ejemplo.com' },
    });
  }

  describe('interceptor', () => {
    it('agrega el token a las peticiones de la API', () => {
      iniciarSesion();
      http.get('/api/cuentas').subscribe();
      expect(control.expectOne('/api/cuentas').request.headers.get('Authorization')).toBe('Bearer abc');
    });

    it('no envía el token a login ni a URLs fuera de /api', () => {
      iniciarSesion();
      http.post('/api/auth/login', {}).subscribe();
      http.get('/health').subscribe();
      expect(control.expectOne('/api/auth/login').request.headers.has('Authorization')).toBe(false);
      expect(control.expectOne('/health').request.headers.has('Authorization')).toBe(false);
    });

    it('ante un 401 cierra la sesión y lleva al login', () => {
      iniciarSesion();
      const navegar = vi.spyOn(router, 'navigate').mockResolvedValue(true);
      let fallo = false;
      http.get('/api/cuentas').subscribe({ error: () => (fallo = true) });

      control.expectOne('/api/cuentas').flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(fallo).toBe(true);
      expect(sesion.estaActiva()).toBe(false);
      expect(navegar).toHaveBeenCalledWith(['/login'], expect.objectContaining({ queryParams: expect.objectContaining({ vencida: 1 }) }));
    });

    it('un 401 en login (credenciales incorrectas) no redirige', () => {
      const navegar = vi.spyOn(router, 'navigate');
      http.post('/api/auth/login', {}).subscribe({ error: () => undefined });
      control.expectOne('/api/auth/login').flush(null, { status: 401, statusText: 'Unauthorized' });
      expect(navegar).not.toHaveBeenCalled();
    });
  });

  describe('guards', () => {
    const ruta = {} as ActivatedRouteSnapshot;
    const estado = { url: '/metas' } as RouterStateSnapshot;

    it('requiereSesion manda al login con la URL de vuelta si no hay sesión', () => {
      const resultado = TestBed.runInInjectionContext(() => requiereSesion(ruta, estado)) as UrlTree;
      expect(router.serializeUrl(resultado)).toBe('/login?volver=%2Fmetas');
    });

    it('requiereSesion deja pasar con sesión', () => {
      iniciarSesion();
      expect(TestBed.runInInjectionContext(() => requiereSesion(ruta, estado))).toBe(true);
    });

    it('soloInvitados manda al dashboard si ya hay sesión', () => {
      iniciarSesion();
      const resultado = TestBed.runInInjectionContext(() => soloInvitados(ruta, estado)) as UrlTree;
      expect(router.serializeUrl(resultado)).toBe('/');
    });
  });
});
