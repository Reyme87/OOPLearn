namespace TaskService.Persistence.Import
{
    public class TaskImportDto
    {
        public Guid LessonId { get; set; }
        public List<TaskItemImportDto> Tasks { get; set; } = new();
    }
}
