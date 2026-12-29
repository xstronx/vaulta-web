import { Component, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Sesion } from '../core/sesion';

/** Estructura de las páginas con sesión: menú lateral + contenido. */
@Component({
  selector: 'app-marco',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  styles: `
    :host { display: grid; grid-template-columns: 252px minmax(0, 1fr); min-height: 100vh; }
    nav {
      background: rgb(255 255 255 / .88); border-right: 1px solid var(--borde);
      padding: 24px 16px; display: flex; flex-direction: column; gap: 5px;
      position: sticky; top: 0; height: 100vh;
      backdrop-filter: blur(14px);
    }
    .marca { font-weight: 750; font-size: 1.18rem; letter-spacing: -.035em; color: var(--texto); padding: 2px 12px 24px; }
    .marca::before { content: '✦'; display: inline-grid; place-items: center; width: 30px; height: 30px; margin-right: 9px; border-radius: 10px; background: var(--primario); color: white; font-size: 15px; vertical-align: -2px; box-shadow: 0 4px 10px rgb(37 99 235 / .24); }
    nav a {
      display: block; padding: 10px 12px; border-radius: 11px;
      color: var(--texto-2); font-weight: 550; font-size: 0.92rem;
      transition: color .15s, background .15s, transform .15s;
    }
    nav a:hover { background: var(--superficie-2); text-decoration: none; color: var(--texto); transform: translateX(2px); }
    nav a.activo { background: var(--primario-suave); color: var(--primario); box-shadow: inset 3px 0 var(--primario); }
    .usuario { margin-top: auto; padding: 16px 10px 0; border-top: 1px solid var(--borde); display: grid; gap: 10px; }
    .usuario span { font-size: 0.85rem; color: var(--texto-2); overflow: hidden; text-overflow: ellipsis; }
    main { padding: 38px clamp(20px, 4vw, 56px); max-width: 1440px; width: 100%; }
    @media (max-width: 760px) {
      :host { grid-template-columns: 1fr; }
      nav { position: sticky; z-index: 5; top: 0; height: auto; flex-direction: row; flex-wrap: nowrap; overflow-x: auto; padding: 10px 12px; gap: 5px; border-right: 0; border-bottom: 1px solid var(--borde); }
      .marca { flex: 0 0 auto; padding: 3px 10px 3px 2px; font-size: 0; }
      .marca::before { margin: 0; }
      nav a { flex: 0 0 auto; padding: 9px 11px; font-size: .84rem; }
      .usuario { flex: 0 0 auto; margin: 0 0 0 auto; border: none; padding: 0 0 0 8px; display: flex; align-items: center; }
      .usuario span { display: none; }
      main { padding: 24px 16px; }
    }
  `,
  template: `
    <nav aria-label="Principal">
      <div class="marca">Vaulta</div>
      <a routerLink="/" routerLinkActive="activo" [routerLinkActiveOptions]="{ exact: true }">Resumen</a>
      <a routerLink="/cuentas" routerLinkActive="activo">Cuentas</a>
      <a routerLink="/pagos" routerLinkActive="activo">Pagos</a>
      <a routerLink="/ingresos" routerLinkActive="activo">Ingresos</a>
      <a routerLink="/metas" routerLinkActive="activo">Metas</a>
      <a routerLink="/categorias" routerLinkActive="activo">Categorías</a>
      <div class="usuario">
        <span>{{ sesion.usuario()?.nombre }}</span>
        <button class="boton secundario chico" type="button" (click)="salir()">Cerrar sesión</button>
      </div>
    </nav>
    <main>
      <router-outlet />
    </main>
  `,
})
export class Marco {
  protected readonly sesion = inject(Sesion);
  private readonly router = inject(Router);

  salir(): void {
    this.sesion.cerrar();
    void this.router.navigate(['/login']);
  }
}
