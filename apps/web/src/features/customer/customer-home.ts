import { Component, computed, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PreviewNav } from '../shared/preview-nav';

@Component({
  selector: 'pertime-customer-home',
  imports: [RouterLink, PreviewNav],
  templateUrl: './customer-home.html',
  styleUrl: './customer-home.scss',
})
export class CustomerHome {
  protected readonly query = signal('');
  protected readonly todayOnly = signal(false);
  protected readonly filterOpen = signal(false);
  protected readonly date = new Intl.DateTimeFormat('fa-IR-u-ca-persian', { weekday: 'long', day: 'numeric', month: 'long' }).format(new Date());
  // Preview-only examples; catalog and appointments will come from the API.
  private readonly appointments = [
    { id: 1, business: 'نام کسب و کار', category: 'خدمات خودرو', services: ['تعویض فیلتر', 'تعویض روغن'], today: true },
    { id: 2, business: 'نام کسب و کار', category: 'آرایشی و بهداشتی', services: ['ترمیم ناخن'], today: false },
  ];
  protected readonly services = computed(() => [...new Set(this.appointments.flatMap(item => item.services))]);
  protected readonly visibleAppointments = computed(() => {
    const query = this.query().trim();
    return this.appointments.filter(item => (!this.todayOnly() || item.today) &&
      [item.business, item.category, ...item.services].some(value => value.includes(query)));
  });
  protected search(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
  }
}
