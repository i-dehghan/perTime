import { signal } from '@angular/core';
import { createPreviewData } from '../catalog/domain/preview-catalog-model';
export const previewData = signal(createPreviewData());
let nextId=100;
export function nextPreviewId():number {return nextId++;}
