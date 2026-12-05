namespace TaskService.Persistence.Import
{
    public class TaskTestCaseImportDto
    {
        public string Input { get; set; } = string.Empty;
        public string ExpectedOutput { get; set; } = string.Empty;
        public bool IsHidden { get; set; }
        public int OrderIndex { get; set; }
    }
}
