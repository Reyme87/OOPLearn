namespace TaskService.Persistence.Import
{
    public class TaskOptionImportDto
    {
        public string Text { get; set; } = string.Empty;
        public bool IsCorrect { get; set; }
        public int OrderIndex { get; set; }
    }
}
