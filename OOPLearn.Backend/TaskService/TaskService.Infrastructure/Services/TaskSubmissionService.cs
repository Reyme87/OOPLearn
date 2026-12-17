using TaskService.Application.DTOs;
using TaskService.Application.Interfaces;
using TaskService.Application.Interfaces.Repositories;
using TaskService.Application.Interfaces.Services;
using TaskService.Domain;
using TaskService.Domain.Models;

namespace TaskService.Infrastructure.Services
{
    public class TaskSubmissionService : ITaskSubmissionService
    {
        private readonly ITaskRepository _taskRepository;
        private readonly ITaskSubmissionRepository _submissionRepository;
        private readonly IAppDbContext _dbContext;

        public TaskSubmissionService(ITaskRepository taskRepository, ITaskSubmissionRepository submissionRepository, IAppDbContext dbContext)
        {
            _taskRepository = taskRepository;
            _submissionRepository = submissionRepository;
            _dbContext = dbContext;
        }

        public async Task<TaskSubmissionDto> SubmitAsync(SubmitTaskDto request, CancellationToken cancellationToken)
        {
            if (request.UserId == Guid.Empty)
                throw new ArgumentException("Не указан пользователь.");

            var task = await _taskRepository.GetByIdAsync(
                request.TaskId, cancellationToken);

            if (task is null)
                throw new KeyNotFoundException("Задание не найдено.");

            var acceptedSubmission =
                await _submissionRepository.GetAcceptedByUserAndTaskAsync(
                    request.UserId, task.Id, cancellationToken);

            if (acceptedSubmission is not null)
                return MapToDto(acceptedSubmission);

            bool isCorrect;

            var submission = new TaskSubmission
            {
                TaskId = task.Id,
                UserId = request.UserId,
                SubmittedAt = DateTime.UtcNow
            };

            switch (task.Type)
            {
                case TaskType.SingleChoice:
                case TaskType.MultipleChoice:
                    {
                        var selectedIds = request.SelectedOptionIds
                            .Distinct()
                            .ToList();

                        if (selectedIds.Count != request.SelectedOptionIds.Count)
                            throw new ArgumentException(
                                "Варианты ответа не должны повторяться.");

                        if (selectedIds.Count == 0)
                            throw new ArgumentException(
                                "Необходимо выбрать ответ.");

                        if (task.Type == TaskType.SingleChoice &&
                            selectedIds.Count != 1)
                        {
                            throw new ArgumentException(
                                "Для этого задания необходимо выбрать только один вариант.");
                        }

                        var selectedOptions = task.Options
                            .Where(option => selectedIds.Contains(option.Id))
                            .ToList();

                        if (selectedOptions.Count != selectedIds.Count)
                            throw new ArgumentException(
                                "Один или несколько вариантов не принадлежат этому заданию.");

                        var correctIds = task.Options
                            .Where(option => option.IsCorrect)
                            .Select(option => option.Id)
                            .ToHashSet();

                        isCorrect = correctIds.Count > 0 &&
                            correctIds.SetEquals(selectedIds);

                        submission.SelectedOptions = selectedIds
                            .Select(optionId => new TaskSubmissionOption
                            {
                                TaskOptionId = optionId
                            })
                            .ToList();

                        break;
                    }

                case TaskType.FillBlank:
                case TaskType.OutputPrediction:
                    {
                        if (string.IsNullOrWhiteSpace(request.AnswerText))
                            throw new ArgumentException(
                                "Необходимо ввести ответ.");

                        if (string.IsNullOrWhiteSpace(task.CorrectAnswer))
                            throw new InvalidOperationException(
                                "Для задания не задан правильный ответ.");

                        submission.AnswerText = request.AnswerText;

                        isCorrect = NormalizeAnswer(request.AnswerText) ==
                            NormalizeAnswer(task.CorrectAnswer);

                        break;
                    }
                case TaskType.CodeBlocks:
                    {
                        var selectedIds = request.SelectedOptionIds;

                        if (selectedIds.Count == 0)
                            throw new ArgumentException(
                                "Необходимо собрать последовательность блоков.");

                        if (selectedIds.Distinct().Count() != selectedIds.Count)
                            throw new ArgumentException(
                                "Блоки кода не должны повторяться.");

                        var taskOptions = task.Options
                            .OrderBy(option => option.OrderIndex)
                            .ToList();

                        var selectedOptions = taskOptions
                            .Where(option => selectedIds.Contains(option.Id))
                            .ToList();

                        if (selectedOptions.Count != selectedIds.Count)
                            throw new ArgumentException(
                                "Один или несколько блоков не принадлежат этому заданию.");

                        var correctIds = taskOptions
                            .Select(option => option.Id)
                            .ToList();

                        isCorrect = correctIds.SequenceEqual(selectedIds);

                        submission.SelectedOptions = selectedIds
                            .Select(optionId => new TaskSubmissionOption
                            {
                                TaskOptionId = optionId
                            })
                            .ToList();

                        break;
                    }

                case TaskType.Code:
                    throw new NotSupportedException(
                        "Выполнение программного кода пока не поддерживается.");

                default:
                    throw new NotSupportedException(
                        "Неизвестный тип задания.");
            }

            submission.Status = isCorrect ? SubmissionStatus.Accepted : SubmissionStatus.Reject;

            submission.Score = isCorrect ? task.Points : 0;

            submission.Feedback = isCorrect ? "Правильный ответ!" : "Ответ неверный. Попробуйте ещё раз.";

            await _submissionRepository.AddAsync(submission, cancellationToken);

            await _dbContext.SaveChangesAsync(cancellationToken);

            return MapToDto(submission);
        }

        private static string NormalizeAnswer(string answer)
        {
            return string.Join(" ", answer.Trim()
                    .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                    .ToLowerInvariant();
        }

        public async Task<TaskSubmissionDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
        {
            var submission = await _submissionRepository.GetByIdAsync( id, cancellationToken);

            return submission is null ? null : MapToDto(submission);
        }

        public async Task<List<TaskSubmissionDto>> GetByUserAsync(Guid userId, CancellationToken cancellationToken)
        {
            var submissions = await _submissionRepository.GetByUserAsync(userId, cancellationToken);

            return submissions.Select(MapToDto).ToList();
        }

        private static TaskSubmissionDto MapToDto(TaskSubmission submission)
        {
            return new TaskSubmissionDto
            {
                Id = submission.Id,
                TaskId = submission.TaskId,
                Status = submission.Status,
                Score = submission.Score,
                Feedback = submission.Feedback,
                SubmittedAt = submission.SubmittedAt
            };
        }
    }
}
