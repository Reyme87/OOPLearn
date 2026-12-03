
using System.Text.Json;
using System.Text.Json.Serialization;
using LessonService.Domain;
using Microsoft.EntityFrameworkCore;

namespace LessonService.Persistence
{
    public static class DbInitializer
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() }
        };

        public static async Task InitializeAsync(
            AppDbContext dbContext,
            CancellationToken cancellationToken = default)
        {
            await dbContext.Database.MigrateAsync(cancellationToken);

            await EnsureCategoriesAsync(dbContext, cancellationToken);

            var contentDirectory = Path.Combine(
                AppContext.BaseDirectory,
                "Content",
                "Lessons");

            if (!Directory.Exists(contentDirectory))
                throw new DirectoryNotFoundException(
                    $"Папка с уроками не найдена: {contentDirectory}");

            var files = Directory.GetFiles(contentDirectory, "*.json");

            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var json = await File.ReadAllTextAsync(file, cancellationToken);

                var lessonData = JsonSerializer.Deserialize<LessonImportDto>(
                    json, JsonOptions);

                if (lessonData == null)
                    throw new InvalidOperationException(
                        $"Не удалось прочитать файл: {file}");

                await ImportLessonAsync(
                    dbContext, lessonData, cancellationToken);
            }
        }

        private static async Task EnsureCategoriesAsync(
            AppDbContext dbContext,
            CancellationToken cancellationToken)
        {
            var categories = new[]
            {
                new Category
                {
                    Title = "Основы ООП",
                    Description = "Основные принципы объектно-ориентированного программирования",
                    OrderIndex = 1
                },
                new Category
                {
                    Title = "Язык программирования C#",
                    Description = "Синтаксис и основные возможности языка C#",
                    OrderIndex = 2
                },
                new Category
                {
                    Title = "Паттерны",
                    Description = "Паттерны проектирования и архитектурные паттерны",
                    OrderIndex = 3
                }
            };

            foreach (var category in categories)
            {
                var exists = await dbContext.Categories
                    .AnyAsync(c => c.Title == category.Title, cancellationToken);

                if (!exists)
                    dbContext.Categories.Add(category);
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        private static async Task ImportLessonAsync(
            AppDbContext dbContext,
            LessonImportDto data,
            CancellationToken cancellationToken)
        {
            var category = await dbContext.Categories
                .FirstOrDefaultAsync(
                    c => c.Title == data.CategoryTitle,
                    cancellationToken);

            if (category == null)
                throw new InvalidOperationException(
                    $"Категория '{data.CategoryTitle}' не найдена.");

            var lesson = await dbContext.Lessons
                .Include(l => l.Sections)
                    .ThenInclude(s => s.Media)
                .FirstOrDefaultAsync(
                    l => l.CategoryId == category.Id
                         && l.Title == data.Title,
                    cancellationToken);

            Console.WriteLine("=== TRACKING DIAGNOSTICS ===");

            Console.WriteLine(
                $"Tracking: {dbContext.ChangeTracker.QueryTrackingBehavior}");

            Console.WriteLine(
                $"Sections count: {lesson?.Sections.Count ?? 0}");

            Console.WriteLine(
                $"Tracked entries: {dbContext.ChangeTracker.Entries().Count()}");

            foreach (var entry in dbContext.ChangeTracker.Entries())
            {
                Console.WriteLine(
                    $"{entry.Entity.GetType().Name} | {entry.State}");
            }

            Console.WriteLine("=== END DIAGNOSTICS ===");

            if (lesson == null)
            {
                lesson = new LessonModel
                {
                    CategoryId = category.Id,
                    Title = data.Title
                };

                dbContext.Lessons.Add(lesson);
            }
            else
            {
                foreach (var section in lesson.Sections)
                {
                    dbContext.LessonMedia.RemoveRange(section.Media);
                }

                dbContext.LessonSections.RemoveRange(lesson.Sections);

                Console.WriteLine("=== ДО УДАЛЕНИЯ ===");

                dbContext.ChangeTracker.DetectChanges();

                foreach (var entry in dbContext.ChangeTracker.Entries<LessonSection>())
                {
                    Console.WriteLine(
                        $"ID: {entry.Entity.Id}, State: {entry.State}");
                }

                await dbContext.SaveChangesAsync(cancellationToken);

                Console.WriteLine("=== ПОСЛЕ УДАЛЕНИЯ ===");

                foreach (var entry in dbContext.ChangeTracker.Entries<LessonSection>())
                {
                    Console.WriteLine(
                        $"ID: {entry.Entity.Id}, State: {entry.State}");
                }

                lesson.Sections.Clear();
            }

            lesson.Description = data.Description;
            lesson.OrderIndex = data.OrderIndex;
            lesson.EstimatedMinutes = data.EstimatedMinutes;

            foreach (var sectionData in data.Sections)
            {
                var section = new LessonSection
                {
                    Title = sectionData.Title,
                    ContentMarkdown = sectionData.ContentMarkdown,
                    CodeExample = sectionData.CodeExample,
                    CodeLanguage = sectionData.CodeLanguage,
                    OrderIndex = sectionData.OrderIndex
                };

                foreach (var mediaData in sectionData.Media)
                {
                    section.Media.Add(new LessonMedia
                    {
                        FileName = mediaData.FileName,
                        S3Key = mediaData.S3Key,
                        ContentType = mediaData.ContentType,
                        MediaType = mediaData.MediaType,
                        Description = mediaData.Description,
                        OrderIndex = mediaData.OrderIndex
                    });
                }

                lesson.Sections.Add(section);

                dbContext.LessonSections.Add(section);
            }

            await dbContext.SaveChangesAsync(cancellationToken);

            foreach (var entry in dbContext.ChangeTracker.Entries<LessonSection>())
            {
                Console.WriteLine(
                    $"Section ID: {entry.Entity.Id}, State: {entry.State}");
            }
        }

        private sealed class LessonImportDto
        {
            public string CategoryTitle { get; set; } = string.Empty;
            public string Title { get; set; } = string.Empty;
            public string Description { get; set; } = string.Empty;
            public int OrderIndex { get; set; }
            public int EstimatedMinutes { get; set; }
            public List<SectionImportDto> Sections { get; set; } = new();
        }

        private sealed class SectionImportDto
        {
            public string Title { get; set; } = string.Empty;
            public string ContentMarkdown { get; set; } = string.Empty;
            public string? CodeExample { get; set; }
            public string? CodeLanguage { get; set; }
            public int OrderIndex { get; set; }
            public List<MediaImportDto> Media { get; set; } = new();
        }

        private sealed class MediaImportDto
        {
            public string FileName { get; set; } = string.Empty;
            public string S3Key { get; set; } = string.Empty;
            public string ContentType { get; set; } = string.Empty;
            public MediaType MediaType { get; set; }
            public string? Description { get; set; }
            public int OrderIndex { get; set; }
        }
    }
}
