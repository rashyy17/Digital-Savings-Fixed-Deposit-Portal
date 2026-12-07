namespace Bank.Api.Services;

// Both manual and automatic triggers share one gate on this single application instance.
public sealed class InterestProcessor(IServiceScopeFactory scopes) : IDisposable {
    private readonly SemaphoreSlim gate = new(1,1);
    public async Task<object> RunAsync(CancellationToken ct) {
        await gate.WaitAsync(ct);
        try {
            await using var scope=scopes.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<BankService>().ProcessInterest(ct);
        } finally { gate.Release(); }
    }
    public void Dispose()=>gate.Dispose();
}

public sealed class InterestWorker(InterestProcessor processor,IConfiguration config,ILogger<InterestWorker> logger) : BackgroundService {
    protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
        if(!config.GetValue("InterestProcessing:Enabled",true)) {
            logger.LogInformation("Automatic interest processing disabled.");return;
        }
        var interval=Math.Clamp(config.GetValue("InterestProcessing:IntervalSeconds",3600),5,86400);
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(interval));
        try {
            do {
                try {
                    var result=await processor.RunAsync(stoppingToken);
                    logger.LogInformation("Automatic interest processing completed: {Result}",System.Text.Json.JsonSerializer.Serialize(result));
                } catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested) { break; }
                catch(Exception e) { logger.LogError(e,"Automatic interest processing failed; the next scheduled run will retry."); }
            } while(await timer.WaitForNextTickAsync(stoppingToken));
        } catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested) { }
    }
}
