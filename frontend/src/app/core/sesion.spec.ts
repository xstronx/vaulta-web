import { TestBed } from '@angular/core/testing';
import { RespuestaAutenticacion } from './modelos';
import { Sesion } from './sesion';

function respuesta(minutosDeVida: number): RespuestaAutenticacion {
  return {
    token: 'token-de-prueba',
    expiraEn: new Date(Date.now() + minutosDeVida * 60_000).toISOString(),
    usuario: { id: 'u1', nombre: 'Ana', email: 'ana@ejemplo.com' },
  };
}

describe('Sesion', () => {
  beforeEach(() => localStorage.clear());

  it('sin datos guardados no hay sesión', () => {
    const sesion = TestBed.inject(Sesion);
    expect(sesion.token()).toBeNull();
    expect(sesion.usuario()).toBeNull();
  });

  it('iniciar guarda el token y el usuario, y persiste en localStorage', () => {
    const sesion = TestBed.inject(Sesion);
    sesion.iniciar(respuesta(60));

    expect(sesion.token()).toBe('token-de-prueba');
    expect(sesion.usuario()?.nombre).toBe('Ana');
    expect(localStorage.getItem('ahorro-personal.sesion')).toContain('token-de-prueba');
  });

  it('un token vencido se descarta y cierra la sesión', () => {
    const sesion = TestBed.inject(Sesion);
    sesion.iniciar(respuesta(-1));

    expect(sesion.token()).toBeNull();
    expect(sesion.usuario()).toBeNull();
    expect(localStorage.getItem('ahorro-personal.sesion')).toBeNull();
  });

  it('cerrar borra los datos', () => {
    const sesion = TestBed.inject(Sesion);
    sesion.iniciar(respuesta(60));
    sesion.cerrar();

    expect(sesion.estaActiva()).toBe(false);
    expect(localStorage.getItem('ahorro-personal.sesion')).toBeNull();
  });

  it('un valor corrupto en localStorage no rompe la aplicación', () => {
    localStorage.setItem('ahorro-personal.sesion', '{no es json');
    expect(TestBed.inject(Sesion).token()).toBeNull();
  });
});
