using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using WattWise.Application;

namespace WattWise.API;

public sealed class FluentValidationActionFilter(
    IValidator<SimulationRequest> simulationValidator,
    IValidator<CreateBuildingRequest> buildingValidator) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var argument in context.ActionArguments.Values)
        {
            FluentValidation.Results.ValidationResult? result = argument switch
            {
                SimulationRequest request => await simulationValidator.ValidateAsync(request, context.HttpContext.RequestAborted),
                CreateBuildingRequest request => await buildingValidator.ValidateAsync(request, context.HttpContext.RequestAborted),
                _ => null
            };
            if (result is null || result.IsValid) continue;
            foreach (var failure in result.Errors) context.ModelState.AddModelError(failure.PropertyName, failure.ErrorMessage);
        }
        if (!context.ModelState.IsValid)
        {
            context.Result = new BadRequestObjectResult(new ValidationProblemDetails(context.ModelState));
            return;
        }
        await next();
    }
}
