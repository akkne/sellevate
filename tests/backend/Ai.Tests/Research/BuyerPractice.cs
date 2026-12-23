using Sellevate.Ai.Features.Dialog.Buyer;
using Sellevate.Ai.Features.Dialog.Models;

namespace Sellevate.Ai.Tests.Research;

/// <summary>Local conversation through the same service as the benchmark. No customer data or external accounts.</summary>
public static class BuyerPractice
{
    public static async Task<int> RunAsync(string[] arguments, TextReader input, TextWriter output)
    {
        if (arguments.FirstOrDefault() == "--list")
        {
            var filter = string.Join(' ', arguments.Skip(1));
            var matches = BuyerCatalog.PublicCases.Where(item =>
                $"{item.Id} {item.Industry} {item.Title} {item.Brief} {item.Goal}".Contains(filter, StringComparison.OrdinalIgnoreCase));
            foreach (var item in matches)
            {
                output.WriteLine($"{item.Id}  ·  {item.Industry}  ·  {item.Title}");
            }

            return 0;
        }

        if (arguments.Length > 2 || arguments.FirstOrDefault() is "--help" or "-h")
        {
            output.WriteLine("Список ситуаций  ·  --list [поиск]");
            output.WriteLine("Тренировка  ·  [ключ сценария] [novice|standard|advanced|expert|professional]");
            return arguments.Length > 2 ? 2 : 0;
        }

        var scenarioId = arguments.FirstOrDefault() ?? "crm-archive";
        var level = arguments.ElementAtOrDefault(1) ?? "standard";
        if (!BuyerCatalog.PublicCases.Any(item => item.Id == scenarioId))
        {
            output.WriteLine("Сценарий не найден. Посмотрите список через --list.");
            return 2;
        }

        try
        {
            BuyerProfile.ParseLevel(level);
        }
        catch (InvalidOperationException exception)
        {
            output.WriteLine(exception.Message);
            return 2;
        }

        await using var probe = new BuyerProbe(localModel: true);
        try
        {
            await probe.StartCaseAsync(scenarioId, level);
            var scenario = DialogSessionDto.FromEntity(probe.Session).Scenario!;
            output.WriteLine($"{scenario.Industry}  ·  {scenario.Title}");
            output.WriteLine(scenario.Brief);
            output.WriteLine(scenario.Goal);
            output.WriteLine();
            output.WriteLine("Локальная тренировка. Вводите реплики по одной. Для разбора нажмите Enter на пустой строке.");
            output.WriteLine("Указывайте только вымышленные данные. При закрытии программы разговор не сохраняется.");

            var index = 0;
            while (true)
            {
                output.Write("Вы  ›  ");
                var text = await input.ReadLineAsync();
                if (string.IsNullOrWhiteSpace(text))
                {
                    break;
                }

                probe.Transport.Seed = 907 + index++;
                var reply = await probe.SayAsync(text.Trim());
                output.WriteLine($"Клиент  ›  {reply.Content}");
                if (reply.IsStopSignal)
                {
                    output.WriteLine("Клиент завершил разговор.");
                    break;
                }
            }

            if (index == 0)
            {
                output.WriteLine("Разговор не начат.");
                return 0;
            }

            probe.Transport.Seed = 945;
            var grade = await probe.GradeAsync();
            if (grade == null)
            {
                return 1;
            }

            var feedback = grade.Feedback;
            output.WriteLine();
            output.WriteLine(feedback.ScoreConfirmed == true ? $"Разбор  ·  {feedback.Score} из 10" : "Разбор без балла");
            if (feedback.ScoreNote != null)
            {
                output.WriteLine(feedback.ScoreNote);
            }

            foreach (var point in feedback.Evidence)
            {
                output.WriteLine($"Ваша реплика №{point.MessageIndex + 1}  ·  «{point.Quote}»");
                if (point.ReplyQuote != null)
                {
                    output.WriteLine($"Ответ клиента  ·  «{point.ReplyQuote}»");
                }

                output.WriteLine(point.Finding);
            }

            output.WriteLine();
            output.WriteLine("Персональный план");
            foreach (var task in feedback.TrainingPlan)
            {
                var day = task.AfterDays == 0 ? "Сегодня" : $"Через {task.AfterDays} дня";
                output.WriteLine($"{day}  ·  {task.Title}");
                output.WriteLine(task.Exercise);
                output.WriteLine($"Пример  ·  {task.Example}");
                output.WriteLine($"Самопроверка  ·  {task.Check}");
                if (task.PracticeScenario is { } next)
                {
                    output.WriteLine($"Ещё один сценарий для этого навыка  ·  {next.Title} ({next.ScenarioId})");
                }
            }

            return 0;
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException
            or System.Text.Json.JsonException or OpenAiException)
        {
            output.WriteLine("Не удалось получить ответ локальной модели. Проверьте llama-server на 127.0.0.1:49387 и длину контекста.");
            return 1;
        }
    }
}
