
using LessonService.Application.Interfaces;
using LessonService.Domain;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Text.Json.Serialization;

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
             IFileStorage fileStorage,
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
                    dbContext,
                    fileStorage,
                    lessonData,
                    contentDirectory,
                    cancellationToken);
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
            IFileStorage fileStorage,
            LessonImportDto data,
            string contentDirectory,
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
                         && l.Code == data.Code,
                    cancellationToken);

            var oldS3Keys = new List<string>();
            var uploadedS3Keys = new List<string>();

            if (lesson == null)
            {
                lesson = new LessonModel
                {
                    Id = Guid.NewGuid(),
                    CategoryId = category.Id,
                    Title = data.Title,
                    Code = data.Code
                };

                dbContext.Lessons.Add(lesson);
            }
            else
            {
                // Запоминаем ключи старых файлов.
                oldS3Keys = lesson.Sections
                    .SelectMany(s => s.Media)
                    .Select(m => m.S3Key)
                    .ToList();

                // Удаляем старые медиа и секции.
                dbContext.LessonMedia.RemoveRange(
                    lesson.Sections.SelectMany(s => s.Media));

                dbContext.LessonSections.RemoveRange(
                    lesson.Sections);

                // Сохраняем прежнюю рабочую логику.
                lesson.Sections.Clear();
            }

            lesson.Description = data.Description;
            lesson.OrderIndex = data.OrderIndex;
            lesson.EstimatedMinutes = data.EstimatedMinutes;

            try
            {
                foreach (var sectionData in data.Sections)
                {
                    var section = new LessonSection
                    {
                        Title = sectionData.Title,
                        ContentMarkdown = sectionData.ContentMarkdown,
                        InteractiveExample = sectionData.InteractiveExample?.GetRawText(),
                        CodeExample = sectionData.CodeExample,
                        CodeLanguage = sectionData.CodeLanguage,
                        OrderIndex = sectionData.OrderIndex
                    };

                    foreach (var mediaData in sectionData.Media)
                    {
                        // Запрещаем обращаться за пределы Images.
                        if (string.IsNullOrWhiteSpace(mediaData.FileName) ||
                            Path.GetFileName(mediaData.FileName) != mediaData.FileName)
                        {
                            throw new InvalidOperationException(
                                $"Некорректное имя файла: {mediaData.FileName}");
                        }

                        var imagesDirectory = Path.Combine(
                            contentDirectory,
                            "Images");

                        var localFilePath = Path.Combine(
                            imagesDirectory,
                            mediaData.FileName);

                        if (!File.Exists(localFilePath))
                        {
                            throw new FileNotFoundException(
                                $"Файл изображения не найден: {localFilePath}");
                        }

                        var extension = Path.GetExtension(mediaData.FileName);

                        var s3Key =
                            $"lessons/{lesson.Id}/{Guid.NewGuid()}{extension}";

                        await using var stream = File.OpenRead(localFilePath);

                        await fileStorage.UploadAsync(
                            stream,
                            s3Key,
                            mediaData.ContentType,
                            cancellationToken);

                        uploadedS3Keys.Add(s3Key);

                        section.Media.Add(new LessonMedia
                        {
                            FileName = mediaData.FileName,
                            S3Key = s3Key,
                            ContentType = mediaData.ContentType,
                            MediaType = mediaData.MediaType,
                            Description = mediaData.Description,
                            OrderIndex = mediaData.OrderIndex
                        });
                    }

                    lesson.Sections.Add(section);

                    dbContext.LessonSections.Add(section);
                }

                // Единственное сохранение изменений урока.
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                // Удаляем новые файлы, если сохранение не удалось.
                foreach (var s3Key in uploadedS3Keys)
                {
                    try
                    {
                        await fileStorage.DeleteAsync(
                            s3Key,
                            CancellationToken.None);
                    }
                    catch (Exception exception)
                    {
                        Console.WriteLine(
                            $"Не удалось удалить новый файл {s3Key}: {exception.Message}");
                    }
                }

                throw;
            }

            // Старые файлы удаляем только после успешного сохранения БД.
            foreach (var s3Key in oldS3Keys)
            {
                try
                {
                    await fileStorage.DeleteAsync(
                        s3Key,
                        CancellationToken.None);
                }
                catch (Exception exception)
                {
                    Console.WriteLine(
                        $"Не удалось удалить старый файл {s3Key}: {exception.Message}");
                }
            }
        }


        private sealed class LessonImportDto
        {
            public string CategoryTitle { get; set; } = string.Empty;
            public string Title { get; set; } = string.Empty;
            public string Code { get; set; } = string.Empty;
            public string Description { get; set; } = string.Empty;
            public int OrderIndex { get; set; }
            public int EstimatedMinutes { get; set; }
            public List<SectionImportDto> Sections { get; set; } = new();
        }

        private sealed class SectionImportDto
        {
            public string Title { get; set; } = string.Empty;
            public string ContentMarkdown { get; set; } = string.Empty;
            public JsonElement? InteractiveExample { get; set; }
            public string? CodeExample { get; set; }
            public string? CodeLanguage { get; set; }
            public int OrderIndex { get; set; }
            public List<MediaImportDto> Media { get; set; } = new();
        }

        private sealed class MediaImportDto
        {
            public string FileName { get; set; } = string.Empty;
            public string ContentType { get; set; } = string.Empty;
            public MediaType MediaType { get; set; }
            public string? Description { get; set; }
            public int OrderIndex { get; set; }
        }
    }
}
