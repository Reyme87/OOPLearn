namespace TaskService.Persistence.Import
{
    public class TaskImportDto
    {
        public Guid LessonId { get; set; }
        public string LessonCode { get; set; } = string.Empty;
        public List<TaskItemImportDto> Tasks { get; set; } = new();
    }
}
