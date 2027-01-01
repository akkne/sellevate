using Sellevate.Learning.Features.Exercises.Configuration;
using Sellevate.Learning.Features.Exercises.Services.Abstract;
using Sellevate.Learning.Features.Exercises.Services.Implementation;
using Sellevate.Learning.Infrastructure.Ai;

namespace Sellevate.Learning.Features.Exercises;

public static class ExerciseDialogServiceCollectionExtensions
{
    public static IServiceCollection AddExerciseDialogServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddScoped<IOpenAiChatService, AiChatClient>();
        services.Configure<ExerciseDialogOptions>(
            configuration.GetSection(ExerciseDialogOptions.SectionName));

        services.AddScoped<IExerciseDialogService, ExerciseDialogService>();

        return services;
    }
}
