using System.Data;
using Meldeplattform.Application.Authorization;
using Meldeplattform.Application.Persistence;
using Meldeplattform.Application.Results;
using Meldeplattform.Domain;
using Meldeplattform.Infrastructure.Identity;
using Meldeplattform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Meldeplattform.Infrastructure.Results;

public sealed class ResultService(
    ApplicationDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    IResultRepository resultRepository,
    IAuditEventRepository auditEventRepository,
    IUnitOfWork unitOfWork) : IResultService
{
    public async Task<IReadOnlyCollection<Result>> ListForAdminAsync(
        Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        if (!await IsActiveAdminAsync(actorUserId, cancellationToken))
        {
            return [];
        }

        return await resultRepository.ListForAdminAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<Result>> ListPublishedForReporterAsync(
        Guid reporterUserId,
        CancellationToken cancellationToken = default)
    {
        if (!await IsActiveReporterAsync(reporterUserId, cancellationToken))
        {
            return [];
        }

        return await resultRepository.ListPublishedForRecipientAsync(reporterUserId, cancellationToken);
    }

    public async Task<Result?> FindPublishedForReporterAsync(
        Guid reporterUserId,
        Guid resultId,
        CancellationToken cancellationToken = default)
    {
        if (!await IsActiveReporterAsync(reporterUserId, cancellationToken))
        {
            return null;
        }

        return await resultRepository.FindPublishedForRecipientAsync(
            resultId,
            reporterUserId,
            cancellationToken);
    }

    public async Task<ResultOperationResult> CreateAsync(
        Guid actorUserId,
        Guid surveyId,
        string title,
        string content,
        CancellationToken cancellationToken = default)
    {
        if (!await IsActiveAdminAsync(actorUserId, cancellationToken))
        {
            return new ResultOperationResult(false, Error: "not_authorized");
        }

        var survey = await dbContext.Surveys
            .SingleOrDefaultAsync(item => item.Id == surveyId, cancellationToken);
        if (survey is null || survey.Status != SurveyStatus.Open)
        {
            return new ResultOperationResult(false, Error: "survey_not_open");
        }

        try
        {
            var result = new Result(surveyId, actorUserId, title, content, DateTimeOffset.UtcNow);
            dbContext.Results.Add(result);
            auditEventRepository.Add(NewAudit(result.Id, actorUserId, "result.create", "Succeeded"));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return new ResultOperationResult(true, result.Id);
        }
        catch (ArgumentException exception)
        {
            return new ResultOperationResult(false, Error: exception.ParamName switch
            {
                "title" => "title_invalid",
                "content" => "content_invalid",
                _ => "invalid_input"
            });
        }
    }

    public Task<ResultOperationResult> UpdateAsync(
        Guid actorUserId,
        Guid resultId,
        string title,
        string content,
        CancellationToken cancellationToken = default)
        => MutateAsync(actorUserId, resultId, "result.update",
            null,
            (result, now) =>
            {
                result.Update(title, content, actorUserId, now);
                return Task.CompletedTask;
            },
            cancellationToken);

    public Task<ResultOperationResult> MarkReadyAsync(
        Guid actorUserId,
        Guid resultId,
        CancellationToken cancellationToken = default)
        => MutateAsync(actorUserId, resultId, "result.ready",
            EnsureOpenSurveyAsync,
            (result, now) =>
            {
                result.MarkReadyForPublication(now);
                return Task.CompletedTask;
            },
            cancellationToken);

    public Task<ResultOperationResult> PublishAsync(
        Guid actorUserId,
        Guid resultId,
        CancellationToken cancellationToken = default)
        => MutateAsync(actorUserId, resultId, "result.publish",
            EnsureOpenSurveyAsync,
            (result, now) =>
            {
                result.Publish(now);
                return Task.CompletedTask;
            },
            cancellationToken);

    public Task<ResultOperationResult> WithdrawAsync(
        Guid actorUserId,
        Guid resultId,
        string reason,
        CancellationToken cancellationToken = default)
        => MutateAsync(actorUserId, resultId, "result.withdraw",
            null,
            (result, now) =>
            {
                result.Withdraw(now, reason);
                return Task.CompletedTask;
            },
            cancellationToken);

    private async Task<ResultOperationResult> MutateAsync(
        Guid actorUserId,
        Guid resultId,
        string action,
        Func<Result, CancellationToken, Task<string?>>? validate,
        Func<Result, DateTimeOffset, Task> mutate,
        CancellationToken cancellationToken)
    {
        if (!await IsActiveAdminAsync(actorUserId, cancellationToken))
        {
            return new ResultOperationResult(false, Error: "not_authorized");
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"""SELECT "id" FROM "results" WHERE "id" = {resultId} FOR UPDATE""",
                cancellationToken);

            var result = await dbContext.Results
                .SingleOrDefaultAsync(item => item.Id == resultId, cancellationToken);
            if (result is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new ResultOperationResult(false, Error: "not_found");
            }

            if (validate is not null)
            {
                var validationError = await validate(result, cancellationToken);
                if (validationError is not null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return new ResultOperationResult(false, Error: validationError);
                }
            }

            await mutate(result, DateTimeOffset.UtcNow);
            auditEventRepository.Add(NewAudit(result.Id, actorUserId, action, "Succeeded"));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new ResultOperationResult(true, result.Id);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new ResultOperationResult(false, Error: "concurrency");
        }
        catch (InvalidOperationException exception)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new ResultOperationResult(false, Error: exception.Message == "Only draft results can be marked ready for publication." ||
                exception.Message == "Only ready results can be published." ||
                exception.Message == "Only published results can be withdrawn." ||
                exception.Message == "Published or withdrawn results cannot be edited."
                    ? "invalid_transition"
                    : "invalid_operation");
        }
        catch (ArgumentException exception)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new ResultOperationResult(false, Error: exception.ParamName switch
            {
                "title" => "title_invalid",
                "content" => "content_invalid",
                "reason" => "withdraw_reason_invalid",
                _ => "invalid_input"
            });
        }
    }

    private async Task<string?> EnsureOpenSurveyAsync(Result result, CancellationToken cancellationToken)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT "id" FROM "surveys" WHERE "id" = {result.SurveyId} FOR UPDATE""",
            cancellationToken);

        var survey = await dbContext.Surveys
            .SingleOrDefaultAsync(item => item.Id == result.SurveyId, cancellationToken);
        return survey is null || survey.Status != SurveyStatus.Open
            ? "survey_not_open"
            : null;
    }

    private async Task<bool> IsActiveAdminAsync(
        Guid actorUserId,
        CancellationToken cancellationToken)
    {
        var user = await userManager.Users
            .SingleOrDefaultAsync(item => item.Id == actorUserId, cancellationToken);
        if (user is null || !user.IsActive || !user.EmailConfirmed)
        {
            return false;
        }

        return (await userManager.GetRolesAsync(user)).Contains(AuthorizationRoles.Admin);
    }

    private async Task<bool> IsActiveReporterAsync(
        Guid reporterUserId,
        CancellationToken cancellationToken)
    {
        var user = await userManager.Users
            .SingleOrDefaultAsync(item => item.Id == reporterUserId, cancellationToken);
        if (user is null || !user.IsActive || !user.EmailConfirmed)
        {
            return false;
        }

        return (await userManager.GetRolesAsync(user)).Contains(AuthorizationRoles.Reporter);
    }

    private static AuditEvent NewAudit(
        Guid resultId,
        Guid actorUserId,
        string action,
        string outcome)
    {
        return new AuditEvent(
            DateTimeOffset.UtcNow,
            actorUserId,
            action,
            "Result",
            resultId.ToString(),
            outcome,
            Guid.NewGuid(),
            null);
    }
}
