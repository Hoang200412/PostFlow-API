using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using PostFlow.Services.Interfaces;

namespace PostFlow.Filters
{
    /// <summary>
    /// Gắn lên endpoint gọi AI: trừ 1 lượt hạn mức ngày của user trước khi chạy action.
    /// Hết lượt → trả HTTP 429 với code AI_QUOTA_EXCEEDED. Action ném lỗi hoặc trả 4xx/5xx → hoàn lại lượt.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
    public sealed class RequireAiQuotaAttribute : Attribute, IAsyncActionFilter
    {
        public const string ExceededCode = "AI_QUOTA_EXCEEDED";
        private readonly AiQuotaType _quotaType;

        public RequireAiQuotaAttribute(AiQuotaType quotaType = AiQuotaType.General)
        {
            _quotaType = quotaType;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var userId = context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                context.Result = new UnauthorizedResult();
                return;
            }

            var quota = context.HttpContext.RequestServices.GetRequiredService<IAiQuotaService>();
            var consume = await quota.TryConsumeAsync(userId, _quotaType);

            if (!consume.Allowed)
            {
                var status = consume.Status;
                var isImage = _quotaType == AiQuotaType.Image;
                var limit = isImage ? status.ImageLimit : status.Limit + status.Bonus;
                var used = isImage ? status.ImageUsed : status.Used;
                var message = isImage
                    ? $"Bạn đã dùng hết {limit} lượt tạo ảnh AI trong ngày của gói {status.Plan}. Hạn mức sẽ được làm mới lúc 00:00 (giờ Việt Nam)."
                    : "Bạn đã dùng hết lượt AI trong ngày. Hạn mức sẽ được làm mới lúc 00:00 (giờ Việt Nam).";

                context.Result = new ObjectResult(new
                {
                    statusCode = StatusCodes.Status429TooManyRequests,
                    code = ExceededCode,
                    quotaType = _quotaType.ToString(),
                    message,
                    plan = status.Plan,
                    limit,
                    used,
                    resetAt = status.ResetAt,
                    timestamp = DateTime.UtcNow
                })
                {
                    StatusCode = StatusCodes.Status429TooManyRequests
                };
                return;
            }

            var executed = await next();

            var failed = (executed.Exception != null && !executed.ExceptionHandled)
                || (executed.Result is IStatusCodeActionResult { StatusCode: >= 400 });
            if (failed)
            {
                await quota.RefundAsync(userId, _quotaType);
            }
        }
    }
}
