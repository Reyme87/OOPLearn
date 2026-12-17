using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using TaskService.Domain.Models;
using TaskService.Persistence.Import;

namespace TaskService.Persistence
{
    public static class DbInitializer
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() }
        };

        public static async Task InitializeAsync(
            AppDbContext context,
            CancellationToken cancellationToken = default)
        {
            await context.Database.MigrateAsync(cancellationToken);

            var contentDirectory = Path.Combine(
                AppContext.BaseDirectory,
                "Content",
                "Tasks");

            if (!Directory.Exists(contentDirectory))
                throw new DirectoryNotFoundException(
                    $"Папка с заданиями не найдена: {contentDirectory}");

            var files = Directory.GetFiles(contentDirectory, "*.json");

            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var json = await File.ReadAllTextAsync(
                    file, cancellationToken);

                var taskData = JsonSerializer.Deserialize<TaskImportDto>(
                    json, JsonOptions);

                if (taskData == null)
                    throw new InvalidOperationException(
                        $"Не удалось прочитать файл: {file}");

                await ImportTasksAsync(
                    context, taskData, cancellationToken);
            }
        }

        private static async Task ImportTasksAsync(
            AppDbContext context,
            TaskImportDto data,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(data.LessonCode))
                throw new InvalidOperationException(
                    "В файле заданий указан пустой LessonCode.");

            if (data.Tasks == null || data.Tasks.Count == 0)
                throw new InvalidOperationException(
                    $"В файле для урока {data.LessonCode} нет заданий.");

            var existingOrderIndexes = await context.Tasks
                .Where(t => t.LessonCode == data.LessonCode)
                .Select(t => t.OrderIndex)
                .ToListAsync(cancellationToken);

            var newTaskData = data.Tasks
                .Where(task => !existingOrderIndexes.Contains(task.OrderIndex))
                .ToList();

            if (newTaskData.Count == 0)
            {
                Console.WriteLine(
                    $"Новых заданий для урока {data.LessonCode} нет.");

                return;
            }

            var tasks = newTaskData.Select(taskData => new TaskModel
            {
                LessonId = data.LessonId,
                LessonCode = data.LessonCode,
                Title = taskData.Title,
                Description = taskData.Description,
                Content = taskData.Content,
                Type = taskData.Type,
                Points = taskData.Points,
                OrderIndex = taskData.OrderIndex,
                CodeLanguage = taskData.CodeLanguage,
                StarterCode = taskData.StarterCode,
                CorrectAnswer = taskData.CorrectAnswer,

                Options = taskData.Options.Select(option => new TaskOption
                {
                    Text = option.Text,
                    IsCorrect = option.IsCorrect,
                    OrderIndex = option.OrderIndex
                }).ToList(),

                TestCases = taskData.TestCases.Select(testCase => new TaskTestCase
                {
                    Input = testCase.Input,
                    ExpectedOutput = testCase.ExpectedOutput,
                    IsHidden = testCase.IsHidden,
                    OrderIndex = testCase.OrderIndex
                }).ToList()

            }).ToList();

            context.Tasks.AddRange(tasks);

            await context.SaveChangesAsync(cancellationToken);

            Console.WriteLine(
                $"Для урока {data.LessonId} импортировано заданий: {tasks.Count}.");
        }
    }
}