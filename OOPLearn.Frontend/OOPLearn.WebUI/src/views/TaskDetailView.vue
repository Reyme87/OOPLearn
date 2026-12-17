<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { api } from '../services/api'
import { marked } from 'marked'
import DOMPurify from 'dompurify'
import AppIcon from '../components/AppIcon.vue'

interface TaskOption {
    id: string
    text: string
    orderIndex: number
}

interface TestCase {
    id: string
    input: string
    expectedOutput: string
}

interface Task {
    id: string
    lessonId: string
    title: string
    description: string
    content: string
    type: string
    points: number
    codeLanguage: string
    starterCode: string
    options: TaskOption[]
    testCases: TestCase[]
}

interface SubmissionResponse {
    submissionId: string
    status: string
    earnedPoints: number
    feedback: string
    submittedAt: {
        seconds: number
        nanos: number
    }
}

const route = useRoute()
const router = useRouter()

const taskId = String(route.params.id)

const task = ref<Task | null>(null)
const loading = ref(true)
const submitting = ref(false)
const error = ref('')
const result = ref<SubmissionResponse | null>(null)

const selectedOptionIds = ref<string[]>([])
const availableBlocks = ref<TaskOption[]>([])
const assembledBlocks = ref<TaskOption[]>([])
const draggedBlockId = ref<string | null>(null)
const submittedCode = ref('')
const answerText = ref('')

const previousSubmission = ref<{
  id: string;
  status: string;
  earnedPoints: number;
  feedback: string;
  submittedAt: string;
} | null>(null);

const isSingleChoice = computed(() => task.value?.type === 'SingleChoice')
const isMultipleChoice = computed(() => task.value?.type === 'MultipleChoice')
const isFillBlank = computed(() => task.value?.type === 'FillBlank')
const isOutputPrediction = computed(() => task.value?.type === 'OutputPrediction')
const isCodeTask = computed(() => task.value?.type === 'CodeSnippet')
const isCodeBlocks = computed(() => task.value?.type === 'CodeBlocks')

const isTextAnswerTask = computed(
    () => isFillBlank.value || isOutputPrediction.value
)

const renderedTaskContent = computed(() => {
    return renderMarkdown(task.value?.content ?? '');
});

function renderMarkdown(content: string): string {
    return DOMPurify.sanitize(marked.parse(content) as string);
}

const isAlreadyCompleted = computed(
  () => previousSubmission.value?.status === 'Accepted'
);

const canSubmit = computed(() => {
    if (!task.value || isAlreadyCompleted.value) return false

    if (isSingleChoice.value || isMultipleChoice.value) {
        return selectedOptionIds.value.length > 0
    }

    if (isTextAnswerTask.value) {
        return answerText.value.trim().length > 0
    }

    if (isCodeTask.value) {
        return submittedCode.value.trim().length > 0
    }
    if (isCodeBlocks.value) {
    return assembledBlocks.value.length === task.value.options.length
        && assembledBlocks.value.length > 0
}

    return false
})

function shuffleBlocks(blocks: TaskOption[]): TaskOption[] {
    const shuffled = [...blocks]

    for (let i = shuffled.length - 1; i > 0; i--) {
        const j = Math.floor(Math.random() * (i + 1))
        ;[shuffled[i], shuffled[j]] = [shuffled[j], shuffled[i]]
    }

    return shuffled
}

function syncCodeBlockSelection() {
    selectedOptionIds.value = assembledBlocks.value.map(block => block.id)
}

function startDragging(event: DragEvent, blockId: string) {
    draggedBlockId.value = blockId

    if (event.dataTransfer) {
        event.dataTransfer.setData('text/plain', blockId)
        event.dataTransfer.effectAllowed = 'move'
    }
}

function dropBlock(
    event: DragEvent,
    destination: 'available' | 'assembled',
    targetId?: string
) {
    event.preventDefault()

    const blockId =
        event.dataTransfer?.getData('text/plain') ||
        draggedBlockId.value

    if (!blockId) return

    const source = availableBlocks.value.some(block => block.id === blockId)
        ? availableBlocks
        : assembledBlocks

    const sourceIndex = source.value.findIndex(block => block.id === blockId)

    if (sourceIndex === -1) return

    const [block] = source.value.splice(sourceIndex, 1)
    const target = destination === 'assembled'
        ? assembledBlocks
        : availableBlocks

    if (targetId) {
        const targetIndex = target.value.findIndex(item => item.id === targetId)

        if (targetIndex !== -1) {
            target.value.splice(targetIndex, 0, block)
        } else {
            target.value.push(block)
        }
    } else {
        target.value.push(block)
    }

    draggedBlockId.value = null
    syncCodeBlockSelection()
}

async function loadTask() {
    loading.value = true
    error.value = ''

    try {
        const response = await api.get<Task>(`/tasks/${taskId}`)
        task.value = response.data
        
        if (response.data.type === 'CodeBlocks') {
            availableBlocks.value = shuffleBlocks(response.data.options)
            assembledBlocks.value = []
            selectedOptionIds.value = []
        }

        submittedCode.value = response.data.starterCode || ''

        await fetchPreviousSubmission()
    } catch (err) {
        console.error(err)
        error.value = 'Не удалось загрузить задание.'
    } finally {
        loading.value = false
    }
}

function toggleOption(optionId: string) {
    if (isSingleChoice.value) {
        selectedOptionIds.value = [optionId]
        return
    }

    if (selectedOptionIds.value.includes(optionId)) {
        selectedOptionIds.value = selectedOptionIds.value.filter(
            id => id !== optionId
        )
    } else {
        selectedOptionIds.value.push(optionId)
    }
}

async function submitSolution() {
    if (!task.value || !canSubmit.value || isAlreadyCompleted.value) return

    if (isCodeTask.value) {
        error.value = 'Проверка программного кода пока не реализована.'
        return
    }

    submitting.value = true
    error.value = ''
    result.value = null

    try {
        const response = await api.post<SubmissionResponse>(
            `/tasks/${taskId}/submissions`,
            {
                selectedOptionIds: selectedOptionIds.value,
                answerText: answerText.value,
                submittedCode: submittedCode.value
            }
        )

        result.value = response.data

        if (response.data.status === 'Accepted') {
            previousSubmission.value = {
                id: response.data.submissionId,
                status: response.data.status,
                earnedPoints: response.data.earnedPoints,
                feedback: response.data.feedback,
                submittedAt: new Date().toISOString()
            }
        }
    } catch (err) {
        console.error(err)
        error.value = 'Не удалось отправить ответ. Попробуйте ещё раз.'
    } finally {
        submitting.value = false
    }
}

function goBack() {
  const lessonCode = route.query.lessonCode;

  if (lessonCode) {
    router.push(`/lesson/${lessonCode}/tasks`);
  } else {
    router.back();
  }
}

function getTaskTypeName(type: string) {
    switch (type) {
        case 'SingleChoice':
            return 'Один вариант ответа'
        case 'MultipleChoice':
            return 'Несколько вариантов ответа'
        case 'FillBlank':
            return 'Заполнение пропуска'
        case 'OutputPrediction':
            return 'Предсказание вывода'
        case 'CodeSnippet':
            return 'Написание кода'
        case 'CodeBlocks':
            return 'Сборка кода из блоков'
        default:
            return 'Практическое задание'
    }
}

async function fetchPreviousSubmission() {
    try {
        const response = await api.get(
            `/tasks/users/submissions`
        )

        const taskSubmissions = response.data.filter(
            (submission: any) => String(submission.taskId) === taskId
        )

        previousSubmission.value =
            taskSubmissions.find(
                (submission: any) => submission.status === 'Accepted'
            ) ?? null

    } catch (error) {
        console.error('Ошибка загрузки результатов задания:', error)
    }
}

onMounted(loadTask)
</script>

<template>
    <main class="task-detail-page">
        <button class="back-button" @click="goBack">
            <AppIcon name="list" :size="18" />
            К списку заданий
        </button>

        <div v-if="loading" class="state-message">
            Загрузка задания...
        </div>

        <div v-else-if="error && !task" class="state-message error">
            {{ error }}
        </div>

        <template v-else-if="task">
            <header class="task-header">
                <div class="task-type">
                    <AppIcon name="book" :size="16" />
                    {{ getTaskTypeName(task.type) }}
                </div>

                <h1>{{ task.title }}</h1>
                <p>{{ task.description }}</p>

                <div class="task-points">
                    <AppIcon name="star" :size="16" />
                    {{ task.points }} баллов
                </div>
            </header>

            <section class="task-content">
                <div v-if="isAlreadyCompleted" class="completed-message">
                    <div class="result-status accepted">
                        <AppIcon name="check" :size="22" />
                        Задание уже выполнено!
                    </div>

                    <p>{{ previousSubmission?.feedback }}</p>

                    <div class="earned-points">
                        Получено баллов:
                        <strong>
                            {{ previousSubmission?.earnedPoints }} / {{ task.points }}
                        </strong>
                    </div>

                    <p>Повторное выполнение этого задания не требуется.</p>
                </div>
                <h2>Условие задания</h2>
                <div
                    class="task-question markdown-content"
                    v-html="renderedTaskContent"
                ></div>
                
                <div v-if="isSingleChoice || isMultipleChoice" class="options">
                    <h3>
                        {{
                            isSingleChoice
                                ? 'Выберите один вариант ответа'
                                : 'Выберите все подходящие варианты'
                        }}
                    </h3>

                    <label
                        v-for="option in task.options"
                        :key="option.id"
                        class="option"
                        :class="{
                            selected: selectedOptionIds.includes(option.id)
                        }"
                    >
                        <input
                            :type="isSingleChoice ? 'radio' : 'checkbox'"
                            :checked="selectedOptionIds.includes(option.id)"
                            @change="toggleOption(option.id)"
                        />

                        <div
                            class="option-text markdown-content"
                            v-html="renderMarkdown(option.text)"
                        ></div>
                    </label>
                </div>

                <div v-else-if="isTextAnswerTask" class="text-answer">
                    <h3>
                        {{
                            isFillBlank
                                ? 'Введите пропущенное значение'
                                : 'Какой результат выведет программа?'
                        }}
                    </h3>

                    <textarea
                        v-model="answerText"
                        rows="4"
                        spellcheck="false"
                        :placeholder="
                            isFillBlank
                                ? 'Введите ответ...'
                                : 'Введите ожидаемый вывод...'
                        "
                    />
                </div>

                <div v-else-if="isCodeTask" class="code-editor">
                    <h3>
                        Ваш код
                        <span v-if="task.codeLanguage">
                            ({{ task.codeLanguage }})
                        </span>
                    </h3>

                    <textarea
                        v-model="submittedCode"
                        rows="12"
                        spellcheck="false"
                        placeholder="Введите решение..."
                    />

                    <p class="code-notice">
                        Автоматическая проверка кода пока находится в разработке.
                    </p>
                </div>

                <div v-else-if="isCodeBlocks" class="code-blocks-editor">
                    <h3>Соберите программу в правильном порядке</h3>

                    <p class="blocks-hint">
                        Перетаскивайте блоки из доступной области в область вашей программы.
                        Порядок блоков можно менять.
                    </p>

                    <div class="blocks-section">
                        <h4>Ваша программа</h4>

                        <div
                            class="blocks-dropzone assembled"
                            @dragover.prevent
                            @drop="dropBlock($event, 'assembled')"
                        >
                            <div
                                v-if="assembledBlocks.length === 0"
                                class="blocks-placeholder"
                            >
                                Перетащите сюда блоки кода...
                            </div>

                            <div
                                v-for="(block, index) in assembledBlocks"
                                :key="block.id"
                                class="code-block assembled-block"
                                draggable="true"
                                @dragstart="startDragging($event, block.id)"
                                @dragover.prevent
                                @drop.stop="dropBlock($event, 'assembled', block.id)"
                            >
                                <span class="block-number">{{ index + 1 }}</span>

                                <code>{{ block.text }}</code>
                            </div>
                        </div>
                    </div>

                    <div class="blocks-section">
                        <h4>Доступные блоки</h4>

                        <div
                            class="blocks-dropzone available"
                            @dragover.prevent
                            @drop="dropBlock($event, 'available')"
                        >
                            <div
                                v-if="availableBlocks.length === 0"
                                class="blocks-placeholder"
                            >
                                Все блоки добавлены в программу.
                            </div>

                            <div
                                v-for="block in availableBlocks"
                                :key="block.id"
                                class="code-block"
                                draggable="true"
                                @dragstart="startDragging($event, block.id)"
                            >
                                <code>{{ block.text }}</code>
                            </div>
                        </div>
                    </div>

                    <p class="blocks-counter">
                        Добавлено блоков: {{ assembledBlocks.length }} из {{ task.options.length }}
                    </p>
                </div>

                <div v-else class="state-message error">
                    Неизвестный тип задания.
                </div>

                <div v-if="error && task" class="error-message">
                    {{ error }}
                </div>

                <button
                    class="submit-button"
                    :disabled="!canSubmit || submitting || isCodeTask"
                    @click="submitSolution"
                >
                    {{ submitting ? 'Отправка...' : 'Отправить ответ' }}
                </button>
                
            </section>

            <section v-if="result" class="result-panel">
                <div
                    class="result-status"
                    :class="result.status.toLowerCase()"
                >
                    <AppIcon
                        :name="result.status === 'Accepted' ? 'check' : 'x'"
                        :size="22"
                    />
                    {{
                        result.status === 'Accepted'
                            ? 'Правильный ответ!'
                            : 'Ответ неверный'
                    }}
                </div>

                <p>{{ result.feedback }}</p>

                <div class="earned-points">
                    Получено баллов:
                    <strong>{{ result.earnedPoints }} / {{ task.points }}</strong>
                </div>
            </section>
        </template>
    </main>
</template>

<style scoped>
.task-detail-page {
    max-width: 900px;
    margin: 0 auto;
    padding: 40px 24px 80px;
    color: #1e293b;
}

.back-button {
    display: flex;
    align-items: center;
    gap: 8px;
    padding: 10px 14px;
    border: 1px solid #e2e8f0;
    border-radius: 10px;
    background: white;
    color: #475569;
    cursor: pointer;
    margin-bottom: 28px;
}

.back-button:hover {
    background: #f8fafc;
}

.task-header {
    margin-bottom: 28px;
}

.task-type {
    display: flex;
    align-items: center;
    gap: 8px;
    color: #6366f1;
    font-size: 14px;
    font-weight: 600;
    margin-bottom: 12px;
}

.task-header h1 {
    font-size: 32px;
    margin: 0 0 12px;
}

.task-header p {
    color: #64748b;
    line-height: 1.6;
}

.task-points {
    display: inline-flex;
    align-items: center;
    gap: 7px;
    margin-top: 12px;
    color: #b45309;
    font-weight: 600;
}

.task-content,
.result-panel {
    padding: 28px;
    border: 1px solid #e2e8f0;
    border-radius: 16px;
    background: white;
}

.task-content h2 {
    margin-top: 0;
    font-size: 21px;
}

.task-question {
    line-height: 1.7;
    white-space: pre-wrap;
    margin-bottom: 28px;
}

.options h3,
.code-editor h3 {
    font-size: 16px;
    margin-bottom: 16px;
}

.option {
    display: flex;
    align-items: flex-start;
    gap: 12px;
    padding: 16px;
    margin-bottom: 10px;
    border: 1px solid #e2e8f0;
    border-radius: 10px;
    cursor: pointer;
    line-height: 1.5;
}

.option.selected {
    border-color: #6366f1;
    background: #eef2ff;
}

.option input {
    margin-top: 4px;
    accent-color: #6366f1;
}

.code-editor textarea {
    width: 100%;
    box-sizing: border-box;
    padding: 16px;
    border: 1px solid #334155;
    border-radius: 10px;
    background: #0f172a;
    color: #e2e8f0;
    font-family: Consolas, monospace;
    font-size: 14px;
    line-height: 1.6;
    resize: vertical;
}

.code-notice {
    color: #b45309;
    font-size: 13px;
}

.submit-button {
    margin-top: 24px;
    padding: 13px 24px;
    border: none;
    border-radius: 10px;
    background: #6366f1;
    color: white;
    font-size: 15px;
    font-weight: 600;
    cursor: pointer;
}

.submit-button:disabled {
    background: #cbd5e1;
    cursor: not-allowed;
}

.error-message,
.state-message.error {
    color: #dc2626;
    margin-top: 16px;
}

.state-message {
    padding: 40px;
    text-align: center;
    color: #64748b;
}

.result-panel {
    margin-top: 24px;
}

.result-status {
    display: flex;
    align-items: center;
    gap: 10px;
    font-size: 18px;
    font-weight: 700;
}

.result-status.accepted {
    color: #16a34a;
}

.result-status.rejected {
    color: #dc2626;
}

.earned-points {
    margin-top: 16px;
    color: #475569;
}

.completed-message {
    padding: 20px;
    margin-bottom: 20px;
    border: 1px solid #bbf7d0;
    border-radius: 12px;
    background: #f0fdf4;
}

.completed-message p {
    color: #475569;
    line-height: 1.6;
}

.text-answer {
    margin-bottom: 24px;
}

.text-answer h3 {
    font-size: 16px;
    margin-bottom: 16px;
}

.text-answer textarea {
    width: 100%;
    box-sizing: border-box;
    padding: 16px;
    border: 1px solid #cbd5e1;
    border-radius: 10px;
    background: #f8fafc;
    color: #1e293b;
    font-family: inherit;
    font-size: 15px;
    line-height: 1.6;
    resize: vertical;
    transition: border-color 0.2s, box-shadow 0.2s;
}

.text-answer textarea:focus {
    outline: none;
    border-color: #6366f1;
    box-shadow: 0 0 0 3px rgba(99, 102, 241, 0.12);
}

.text-answer textarea::placeholder {
    color: #94a3b8;
}

/* Markdown-контент задания */
.task-question {
    white-space: normal;
    line-height: 1.7;
    margin-bottom: 28px;
}

.markdown-content :deep(p) {
    margin: 0 0 1rem;
}

.markdown-content :deep(p:last-child) {
    margin-bottom: 0;
}

/* Встроенный код */
.markdown-content :deep(code) {
    padding: 0.15rem 0.4rem;
    border-radius: 0.35rem;
    background: #f1f5f9;
    color: #db2777;
    font-family: Consolas, monospace;
    font-size: 0.9em;
}

/* Блоки кода */
.markdown-content :deep(pre) {
    margin: 1rem 0;
    padding: 1.25rem;
    overflow-x: auto;
    border-radius: 0.75rem;
    background: #0f172a;
    color: #e2e8f0;
}

.markdown-content :deep(pre code) {
    padding: 0;
    background: transparent;
    color: inherit;
    font-size: 0.95rem;
    line-height: 1.7;
}

/* Списки */
.markdown-content :deep(ul),
.markdown-content :deep(ol) {
    padding-left: 1.5rem;
    margin: 0.75rem 0 1rem;
}

.markdown-content :deep(li) {
    margin-bottom: 0.4rem;
}

/* Заголовки */
.markdown-content :deep(h1),
.markdown-content :deep(h2),
.markdown-content :deep(h3),
.markdown-content :deep(h4) {
    margin: 1.25rem 0 0.75rem;
    color: #1e293b;
}

/* Таблицы */
.markdown-content :deep(table) {
    width: 100%;
    border-collapse: collapse;
    margin: 1rem 0;
}

.markdown-content :deep(th),
.markdown-content :deep(td) {
    padding: 0.75rem;
    border: 1px solid #e2e8f0;
    text-align: left;
}

.markdown-content :deep(th) {
    background: #f1f5f9;
}

.option-text {
    flex: 1;
    min-width: 0;
}

.option-text :deep(p:first-child) {
    margin-top: 0;
}

.option-text :deep(p:last-child) {
    margin-bottom: 0;
}

.code-blocks-editor {
    margin-top: 28px;
}

.code-blocks-editor h3 {
    font-size: 18px;
    margin-bottom: 8px;
}

.blocks-hint {
    color: #64748b;
    font-size: 14px;
    line-height: 1.6;
    margin-bottom: 24px;
}

.blocks-section {
    margin-bottom: 24px;
}

.blocks-section h4 {
    margin-bottom: 12px;
    font-size: 15px;
}

.blocks-dropzone {
    display: flex;
    flex-direction: column;
    gap: 8px;
    min-height: 90px;
    padding: 14px;
    border: 2px dashed #cbd5e1;
    border-radius: 12px;
    background: #f8fafc;
}

.blocks-dropzone.assembled {
    border-color: #818cf8;
    background: #eef2ff;
}

.blocks-placeholder {
    display: flex;
    align-items: center;
    justify-content: center;
    min-height: 60px;
    color: #94a3b8;
    font-size: 14px;
    text-align: center;
}

.code-block {
    display: flex;
    align-items: center;
    gap: 12px;
    padding: 13px 16px;
    border: 1px solid #cbd5e1;
    border-radius: 9px;
    background: white;
    cursor: grab;
    transition: border-color 0.2s, background 0.2s;
}

.code-block:hover {
    border-color: #6366f1;
    background: #eef2ff;
}

.code-block:active {
    cursor: grabbing;
}

.code-block code {
    color: #334155;
    font-family: Consolas, monospace;
    font-size: 14px;
    white-space: pre-wrap;
    overflow-wrap: anywhere;
}

.assembled-block {
    border-color: #a5b4fc;
}

.block-number {
    display: flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    width: 24px;
    height: 24px;
    border-radius: 6px;
    background: #e0e7ff;
    color: #4338ca;
    font-size: 12px;
    font-weight: 700;
}

.blocks-counter {
    color: #64748b;
    font-size: 13px;
}
</style>
