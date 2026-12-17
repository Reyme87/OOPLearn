export type InteractiveExampleType = 'input' | 'choice' | 'actions';

export interface InteractiveExample {
  type: InteractiveExampleType;
  title?: string;
  description?: string;

  input?: {
    label: string;
    placeholder?: string;
    defaultValue?: string;
  };

  choices?: {
    label: string;
    value: string;
    result: string;
  }[];

  actions?: {
    label: string;
    result: string;
    success?: boolean;
    operation?: 'deposit' | 'directAccess';
  }[];
}