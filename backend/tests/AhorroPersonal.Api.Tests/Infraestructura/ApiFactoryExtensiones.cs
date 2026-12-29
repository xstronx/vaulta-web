using System.Net.Http.Headers;
using System.Net.Http.Json;
using AhorroPersonal.Api.Funcionalidades.Autenticacion;

namespace AhorroPersonal.Api.Tests.Infraestructura;

public static class ApiFactoryExtensiones
{
    /// <summary>Registra un usuario nuevo y devuelve un cliente HTTP que envía su token.</summary>
    public static async Task<(HttpClient Cliente, UsuarioDto Usuario)> CrearClienteAutenticado(this ApiFactory api)
    {
        var cliente = api.CreateClient();
        var respuesta = await cliente.PostAsJsonAsync("/api/auth/registro", new SolicitudRegistro(
            "Usuario de prueba", $"prueba-{Guid.NewGuid():N}@correo.com", "Ahorro2026!"));
        respuesta.EnsureSuccessStatusCode();

        var auth = (await respuesta.Content.ReadFromJsonAsync<RespuestaAutenticacion>())!;
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return (cliente, auth.Usuario);
    }
}
