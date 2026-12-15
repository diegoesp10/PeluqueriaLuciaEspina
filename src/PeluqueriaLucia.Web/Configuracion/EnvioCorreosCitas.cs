using PeluqueriaLucia.Application.Agenda;

namespace PeluqueriaLucia.Web.Configuracion;

internal sealed class EnvioCorreosCitas(IServiceScopeFactory scopes, ILogger<EnvioCorreosCitas> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                if (Environment.GetEnvironmentVariable("PELUQUERIA_CORREO_ACTIVO") != "true") continue;
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<IComunicacionesCitas>().ProcesarColaAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
                catch (Exception ex) { logger.LogError(ex, "No se ha podido procesar la cola de comunicaciones de citas."); }
                // Avisos al salón de citas confirmadas («Confirmación de citas» del panel): no esperan a nadie
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<AvisosSalonService>().ProcesarAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
                catch (Exception ex) { logger.LogError(ex, "No se han podido enviar los avisos de citas confirmadas al salón."); }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}
