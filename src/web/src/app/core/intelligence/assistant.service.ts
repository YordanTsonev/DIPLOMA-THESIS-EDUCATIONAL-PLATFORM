import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface MaterialSummary {
  readonly materialId: string;
  readonly title: string;
  readonly text: string;
  readonly pageCount: number;
}

export type MaterialIndexStatus = 'pending' | 'indexed' | 'unsupported' | 'empty' | 'failed';

export interface MaterialIndexState {
  readonly materialId: string;
  readonly status: MaterialIndexStatus;
}

@Injectable({ providedIn: 'root' })
export class AssistantService {
  private readonly http = inject(HttpClient);

  states(): Promise<MaterialIndexState[]> {
    return firstValueFrom(this.http.get<MaterialIndexState[]>('/api/v1/assistant/materials/states'));
  }

  summarise(materialId: string): Promise<MaterialSummary> {
    return firstValueFrom(
      this.http.post<MaterialSummary>(`/api/v1/assistant/materials/${materialId}/summary`, {}),
    );
  }
}
