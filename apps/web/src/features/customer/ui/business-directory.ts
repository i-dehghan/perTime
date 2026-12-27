import { CustomerConnection } from './customer-connected';
import { CustomerExplore } from './customer-explore';
import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { activeBusinessCategories, availableBusinesses, savedBusinessIds } from './business-directory-state';
import { businessRating, filterBusinesses, type BusinessCard } from '../domain/business-directory-model';
import { customerReviews } from '../../design-preview/preview-state';
import { toggleSaved } from '../../design-preview/preview-interactions';

@Component({selector:'pertime-business-directory',imports:[CustomerExplore,RouterLink],templateUrl:'./business-directory.html',styleUrl:'./business-directory.scss'})
export class BusinessDirectory {
  readonly connection=new CustomerConnection();
  private readonly route=inject(ActivatedRoute);
  readonly savedOnly=this.route.snapshot.data['screen']==='saved';
  readonly query=signal('');
  readonly category=signal('');
  readonly categories=activeBusinessCategories;
  readonly savedIds=savedBusinessIds;
  readonly visible=computed(()=>filterBusinesses(availableBusinesses(),this.query(),this.category(),this.savedOnly?this.savedIds():undefined));
  readonly number=new Intl.NumberFormat('fa-IR');
  readonly decimal=new Intl.NumberFormat('fa-IR',{minimumFractionDigits:1,maximumFractionDigits:1});
  score(b:BusinessCard){return this.decimal.format(businessRating(b,customerReviews()).score);}
  count(b:BusinessCard){return this.number.format(businessRating(b,customerReviews()).count);}
  toggle(id:string){if(availableBusinesses().some(b=>b.id===id))this.savedIds.update(ids=>toggleSaved(ids,id));}
}
