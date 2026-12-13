<script setup lang="ts">
import { ref } from 'vue';
import type { InteractiveExample } from '../types/interactiveExample';

const props = defineProps<{
  code: string;
  language?: string;
  example?: InteractiveExample;
}>();

const inputValue = ref(
  props.example?.input?.defaultValue ?? ''
);

const selectedResult = ref<string | null>(null);
const actionResult = ref<string | null>(null);
const actionSuccess = ref<boolean | null>(null);
const balance = ref(0);

const runInput = () => {
  const value = inputValue.value.trim();

  if (!value) {
    selectedResult.value = 'Введите значение.';
    return;
  }

  selectedResult.value = `Введённое значение: ${value}`;
};

const selectChoice = (result: string) => {
  selectedResult.value = result;
};

const runAction = (
  action: NonNullable<InteractiveExample['actions']>[number]
) => {
  if (action.operation === 'deposit') {
    const amount = Number(inputValue.value);

    if (!Number.isFinite(amount) || amount <= 0) {
      actionResult.value = 'Введите корректную положительную сумму.';
      actionSuccess.value = false;
      return;
    }

    balance.value += amount;

    actionResult.value =
      `Счёт пополнен на ${amount}. Текущий баланс: ${balance.value}.`;

    actionSuccess.value = true;
    return;
  }

  actionResult.value = action.result;
  actionSuccess.value = action.success ?? null;
};
</script>

<template>
  <div class="code-example">
    <div class="code-header">
      <span>{{ example?.title || 'Пример кода' }}</span>
      <span>{{ language || 'C#' }}</span>
    </div>

    <pre><code>{{ code }}</code></pre>

    <div v-if="example?.description" class="example-description">
      {{ example.description }}
    </div>

    <!-- Режим ввода -->
    <div v-if="example?.type === 'input'" class="interactive-panel">
      <label>{{ example.input?.label || 'Введите значение' }}</label>

      <input
        v-model="inputValue"
        type="text"
        :placeholder="example.input?.placeholder || 'Введите значение'"
      />

      <button @click="runInput">
        Выполнить
      </button>

      <div v-if="selectedResult" class="result">
        {{ selectedResult }}
      </div>
    </div>

    <!-- Режим выбора -->
    <div v-else-if="example?.type === 'choice'" class="interactive-panel">
      <p>Выберите вариант:</p>

      <button
        v-for="choice in example.choices"
        :key="choice.value"
        @click="selectChoice(choice.result)"
      >
        {{ choice.label }}
      </button>

      <div v-if="selectedResult" class="result">
        {{ selectedResult }}
      </div>
    </div>

    <!-- Режим действий -->
    <div v-else-if="example?.type === 'actions'" class="interactive-panel">
      <p>Выберите действие:</p>

      <div v-if="example.input" class="input-group">
        <label>{{ example.input.label }}</label>

        <input
          v-model="inputValue"
          type="number"
          :placeholder="example.input.placeholder"
        />

        <div class="balance-display">
          <span>Текущий баланс</span>
          <strong>{{ balance }}</strong>
        </div>
      </div>

      <button
        v-for="(action, index) in example.actions"
        :key="index"
        @click="runAction(action)"
      >
        {{ action.label }}
      </button>

      <div
        v-if="actionResult"
        class="result"
        :class="{
          success: actionSuccess === true,
          error: actionSuccess === false
        }"
      >
        {{ actionResult }}
      </div>
    </div>
  </div>
</template>

<style scoped>

.code-example {
  overflow: hidden;
  border: 1px solid #303030;
  border-radius: 14px;
  background: #1e1e1e;
  color: #f3f4f6;
  margin: 24px 0;
  box-shadow: 0 5px 18px rgba(0, 0, 0, 0.12);
}

.code-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 14px 18px;
  background: #292929;
  color: #f9fafb;
  font-size: 15px;
  font-weight: 600;
}

.code-header span:last-child {
  color: #a5b4fc;
  font-size: 12px;
  text-transform: uppercase;
}

.code-example pre {
  margin: 0;
  padding: 20px;
  overflow-x: auto;
  background: #1e1e1e;
  color: #d4d4d4;
  font-family: Consolas, Monaco, monospace;
  font-size: 13px;
  line-height: 1.65;
  white-space: pre;
}

.example-description {
  padding: 14px 20px;
  color: #cbd5e1;
  background: #252525;
  font-size: 14px;
  line-height: 1.5;
}

.interactive-panel {
  display: flex;
  flex-direction: column;
  gap: 14px;
  padding: 20px;
  background: #f8fafc;
  color: #1e293b;
  border-top: 1px solid #e2e8f0;
}

.interactive-panel p {
  margin: 0;
  font-size: 14px;
  font-weight: 600;
  color: #334155;
}

.input-group {
  display: flex;
  flex-direction: column;
  gap: 9px;
}

.input-group label {
  font-size: 13px;
  font-weight: 600;
  color: #475569;
}

.interactive-panel input {
  width: 100%;
  box-sizing: border-box;
  padding: 11px 13px;
  border: 1px solid #cbd5e1;
  border-radius: 8px;
  background: white;
  color: #0f172a;
  font-size: 15px;
  outline: none;
  transition: border-color 0.2s, box-shadow 0.2s;
}

.interactive-panel input:focus {
  border-color: #3b82f6;
  box-shadow: 0 0 0 3px rgba(59, 130, 246, 0.13);
}

.balance-display {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 13px 15px;
  border-radius: 9px;
  background: #eff6ff;
  border: 1px solid #dbeafe;
}

.balance-display span {
  font-size: 13px;
  color: #475569;
}

.balance-display strong {
  font-size: 19px;
  color: #2563eb;
  font-weight: 700;
}

.interactive-panel button {
  width: 100%;
  padding: 11px 16px;
  border: none;
  border-radius: 8px;
  background: #2563eb;
  color: white;
  font-size: 14px;
  font-weight: 600;
  cursor: pointer;
  transition: background 0.2s, transform 0.15s;
}

.interactive-panel button:hover {
  background: #1d4ed8;
}

.interactive-panel button:active {
  transform: scale(0.99);
}

.result {
  padding: 13px 15px;
  border-radius: 8px;
  font-size: 14px;
  line-height: 1.5;
  background: #e2e8f0;
  color: #334155;
  border: 1px solid #cbd5e1;
}

.result.success {
  background: #ecfdf5;
  color: #047857;
  border-color: #a7f3d0;
}

.result.error {
  background: #fef2f2;
  color: #b91c1c;
  border-color: #fecaca;
}

@media (max-width: 600px) {
  .code-example {
    border-radius: 10px;
  }

  .code-example pre {
    padding: 14px;
    font-size: 12px;
  }

  .interactive-panel {
    padding: 15px;
  }
}

</style>
