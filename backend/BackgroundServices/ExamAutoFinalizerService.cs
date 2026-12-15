using ExamSphere.Api.Data;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.BackgroundServices;

public class ExamAutoFinalizerService : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(15);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ExamAutoFinalizerService> _logger;

    public ExamAutoFinalizerService(
        IServiceScopeFactory scopeFactory,
        ILogger<ExamAutoFinalizerService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                {
                    break;
                }

                await ProcessExpiredAttemptsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled error in ExamAutoFinalizerService polling loop.");
            }
        }
    }

    private async Task ProcessExpiredAttemptsAsync(CancellationToken ct)
    {
        List<Guid> expiredAttemptIds;
        using (var queryScope = _scopeFactory.CreateScope())
        {
            var db = queryScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = DateTime.UtcNow;

            expiredAttemptIds = await db.ExamAttempts
                .AsNoTracking()
                .Where(a => a.Status == AttemptStatus.InProgress && a.ExpiresAt <= now)
                .Select(a => a.Id)
                .ToListAsync(ct);
        }

        foreach (var attemptId in expiredAttemptIds)
        {
            try
            {
                using var attemptScope = _scopeFactory.CreateScope();
                var evaluationService = attemptScope.ServiceProvider.GetRequiredService<EvaluationService>();
                await evaluationService.FinalizeAndEvaluateAsync(attemptId, isAutoFinalized: true, ct);
                _logger.LogInformation("Auto-finalized expired exam attempt {AttemptId}.", attemptId);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to auto-finalize expired exam attempt {AttemptId}.", attemptId);
            }
        }
    }
}
