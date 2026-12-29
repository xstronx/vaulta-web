import { Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Api } from '../core/api';
import { mensajeDeError } from '../core/formato';
import { Categoria, TipoCategoria } from '../core/modelos';

@Component({
  selector: 'app-categorias',
  imports: [ReactiveFormsModule],
  template: `
    <div class="pagina">
      <div class="encabezado">
        <div>
          <h1>Categorías</h1>
          <p>Las predefinidas no se pueden cambiar. Las tuyas se pueden renombrar o eliminar si no tienen operaciones.</p>
        </div>
      </div>

      <form class="tarjeta formulario" [formGroup]="formulario" (ngSubmit)="crear()" novalidate>
        <h2>Nueva categoría</h2>
        @if (errorFormulario()) { <div class="alerta error" role="alert">{{ errorFormulario() }}</div> }
        <div class="campos">
          <label class="campo"><span>Nombre</span>
            <input formControlName="nombre" maxlength="50" placeholder="Seguro médico, Colegio…" />
          </label>
          <label class="campo"><span>Tipo</span>
            <select formControlName="tipo">
              <option value="Pago">Pago</option>
              <option value="Ingreso">Ingreso</option>
            </select>
          </label>
        </div>
        <div class="acciones">
          <button class="boton" type="submit" [disabled]="guardando()">{{ guardando() ? 'Guardando…' : 'Crear categoría' }}</button>
        </div>
      </form>

      @if (error()) { <div class="alerta error" role="alert">{{ error() }}</div> }

      <div class="rejilla-2">
        @for (grupo of grupos(); track grupo.tipo) {
          <section class="tarjeta">
            <h2>{{ grupo.titulo }}</h2>
            <ul class="lista">
              @for (c of grupo.categorias; track c.id) {
                <li>
                  @if (editando() === c.id) {
                    <span class="acciones" style="flex:1">
                      <input #nuevoNombre [value]="c.nombre" maxlength="50" style="flex:1"
                             (keydown.enter)="renombrar(c, nuevoNombre.value)" (keydown.escape)="editando.set(null)" />
                      <button class="boton chico" type="button" (click)="renombrar(c, nuevoNombre.value)">Guardar</button>
                      <button class="boton secundario chico" type="button" (click)="editando.set(null)">Cancelar</button>
                    </span>
                  } @else {
                    <span>{{ c.nombre }} @if (c.esPredefinida) { <span class="insignia">Predefinida</span> }</span>
                    @if (!c.esPredefinida) {
                      <span class="acciones">
                        <button class="boton secundario chico" type="button" (click)="editando.set(c.id)">Renombrar</button>
                        <button class="boton peligro chico" type="button" (click)="eliminar(c)">Eliminar</button>
                      </span>
                    }
                  }
                </li>
              }
            </ul>
          </section>
        }
      </div>
    </div>
  `,
})
export class Categorias {
  private readonly api = inject(Api);

  readonly categorias = signal<Categoria[]>([]);
  readonly grupos = computed(() => ([
    { tipo: 'Pago' as TipoCategoria, titulo: 'Pagos' },
    { tipo: 'Ingreso' as TipoCategoria, titulo: 'Ingresos' },
  ]).map(g => ({ ...g, categorias: this.categorias().filter(c => c.tipo === g.tipo) })));
  readonly editando = signal<string | null>(null);
  readonly guardando = signal(false);
  readonly error = signal<string | null>(null);
  readonly errorFormulario = signal<string | null>(null);

  readonly formulario = inject(FormBuilder).nonNullable.group({
    nombre: ['', [Validators.required, Validators.maxLength(50)]],
    tipo: ['Pago' as TipoCategoria],
  });

  constructor() {
    this.api.categorias().subscribe({
      next: c => this.categorias.set(c),
      error: e => this.error.set(mensajeDeError(e)),
    });
  }

  crear(): void {
    const { nombre, tipo } = this.formulario.getRawValue();
    if (!nombre.trim()) {
      this.errorFormulario.set('Escribe un nombre.');
      return;
    }
    this.guardando.set(true);
    this.errorFormulario.set(null);
    this.api.crearCategoria(nombre.trim(), tipo).subscribe({
      next: c => {
        this.categorias.update(lista => [...lista, c]);
        this.formulario.reset({ nombre: '', tipo });
        this.guardando.set(false);
      },
      error: e => {
        this.errorFormulario.set(mensajeDeError(e));
        this.guardando.set(false);
      },
    });
  }

  renombrar(categoria: Categoria, nombre: string): void {
    if (!nombre.trim() || nombre.trim() === categoria.nombre) {
      this.editando.set(null);
      return;
    }
    this.api.renombrarCategoria(categoria.id, nombre.trim()).subscribe({
      next: actualizada => {
        this.categorias.update(lista => lista.map(c => (c.id === actualizada.id ? actualizada : c)));
        this.editando.set(null);
        this.error.set(null);
      },
      error: e => this.error.set(mensajeDeError(e)),
    });
  }

  eliminar(categoria: Categoria): void {
    if (!confirm(`¿Eliminar la categoría "${categoria.nombre}"?`)) return;
    this.api.eliminarCategoria(categoria.id).subscribe({
      next: () => {
        this.categorias.update(lista => lista.filter(c => c.id !== categoria.id));
        this.error.set(null);
      },
      error: e => this.error.set(mensajeDeError(e)),
    });
  }
}
