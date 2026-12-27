import { computed, signal } from '@angular/core';
import { previewData } from '../../shared/preview-catalog';
import { categoriesOf, servicesOf } from '../../catalog/domain/preview-catalog-model';
import { demoBusinesses, type BusinessCard } from '../domain/business-directory-model';

// Keep bookmarks in memory only, independent of the catalog category identity.
export const savedBusinessIds = signal<string[]>([]);
export const activeBusinessCategories = computed(()=>categoriesOf(previewData()));
export const availableBusinesses = computed<BusinessCard[]>(()=>demoBusinesses.flatMap(b=>{
  const category=activeBusinessCategories().find(c=>String(c.id)===b.categoryId);
  if(!category)return [];
  return [{...b,categoryName:category.values['name'],services:servicesOf(previewData(),b.categoryId).filter(s=>b.serviceIds.includes(s.id)).map(s=>({id:s.id,name:s.values['name']}))}];
}));
