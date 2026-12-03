namespace ApiGateway.Dtos
{
    public class SubmitTaskRequest
    {
        public List<string> SelectedOptionIds { get; set; } = new();

        public string? AnswerText { get; set; }

        public string? SubmittedCode { get; set; }
    }
}
