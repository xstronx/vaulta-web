import { computed, Injectable, signal } from '@angular/core';
import { RespuestaAutenticacion, Usuario } from './modelos';

const CLAVE = 'ahorro-personal.sesion';

interface DatosSesion {
  token: string;
  expiraEn: string;
  usuario: Usuario;
}

/**
 * Guarda el token JWT en localStorage (decisión 2.9) y expone la sesión como signal.
 * El token dura 60 minutos y no se renueva (decisión 2.8): al vencer, hay que volver a entrar.
 */
@Injectable({ providedIn: 'root' })
export class Sesion {
  private readonly datos = signal<DatosSesion | null>(Sesion.leer());

  readonly usuario = computed(() => this.datos()?.usuario ?? null);

  /** Token vigente, o null si no hay sesión o ya venció. */
  token(): string | null {
    const datos = this.datos();
    if (!datos) return null;
    if (new Date(datos.expiraEn).getTime() <= Date.now()) {
      this.cerrar();
      return null;
    }
    return datos.token;
  }

  estaActiva(): boolean {
    return this.token() !== null;
  }

  iniciar(respuesta: RespuestaAutenticacion): void {
    const datos: DatosSesion = { token: respuesta.token, expiraEn: respuesta.expiraEn, usuario: respuesta.usuario };
    localStorage.setItem(CLAVE, JSON.stringify(datos));
    this.datos.set(datos);
  }

  cerrar(): void {
    localStorage.removeItem(CLAVE);
    this.datos.set(null);
  }

  private static leer(): DatosSesion | null {
    try {
      const texto = localStorage.getItem(CLAVE);
      return texto ? (JSON.parse(texto) as DatosSesion) : null;
    } catch {
      return null;
    }
  }
}
