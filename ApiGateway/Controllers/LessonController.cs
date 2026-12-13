using Lesson;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace ApiGateway.Controllers
{
    [ApiController]
    [Route("api/lessons")]
    public class LessonController : ControllerBase
    {
        private readonly LessonsService.LessonsServiceClient _lessonClient;

        public LessonController(LessonsService.LessonsServiceClient lessonClient) => _lessonClient = lessonClient;

        [HttpGet("categories")]
        public async Task<IActionResult> GetCategories()
        {
            var response = await _lessonClient.GetCategoriesAsync(new EmptyRequest());

            return Ok(response.Categories);
        }

        [HttpGet("categories/{categoryId}/lessons")]
        public async Task<IActionResult> GetLessonsByCategory(string categoryId)
        {
            var request = new CategoryRequest { CategoryId = categoryId };
            var response = await _lessonClient.GetLessonsByCategoriesAsync(request);

            return Ok(response.Lessons);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetLessonDetails(string id)
        {
            var request = new LessonDetailRequest { LessonId = id };
            var response = await _lessonClient.GetLessonDetailsAsync(request);

            var result = new
            {
                response.Id,
                response.CategoryId,
                response.Title,
                response.Description,
                response.EstimatedMinutes,

                Sections = response.Sections.Select(section => new
                {
                    section.Id,
                    section.Title,
                    section.ContentMarkdown,
                    section.CodeExample,
                    section.CodeLanguage,
                    section.OrderIndex,

                    InteractiveExample = string.IsNullOrWhiteSpace(section.InteractiveExample)
                        ? (JsonElement?)null
                        : JsonDocument.Parse(section.InteractiveExample).RootElement.Clone(),

                    section.Media
                })
            };

            return Ok(result);
        }
    }
}
