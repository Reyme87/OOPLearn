using TaskService.Domain;

namespace TaskService.Persistence.Import
{
    public class TaskItemImportDto
    {
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public TaskType Type { get; set; }
        public int Points { get; set; }
        public int OrderIndex { get; set; }

        public string? CodeLanguage { get; set; }
        public string? StarterCode { get; set; }
        public string? CorrectAnswer { get; set; }

        public List<TaskOptionImportDto> Options { get; set; } = new();
        public List<TaskTestCaseImportDto> TestCases { get; set; } = new();
    }
}
