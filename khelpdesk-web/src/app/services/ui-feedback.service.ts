import { Injectable, PLATFORM_ID, inject, signal, computed } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { Lang, TRANSLATIONS } from '../i18n/translations';

export interface ToastMessage {
  id: number;
  type: 'success' | 'error' | 'info';
  text: string;
}

@Injectable({ providedIn: 'root' })
export class UiFeedbackService {
  private readonly platformId = inject(PLATFORM_ID);
  private readonly isBrowser = isPlatformBrowser(this.platformId);

  readonly lang = signal<Lang>(this.getInitialLang());
  readonly activeRequests = signal<number>(0);
  readonly isLoading = computed(() => this.activeRequests() > 0);
  readonly toasts = signal<ToastMessage[]>([]);

  private nextToastId = 1;

  private getInitialLang(): Lang {
    if (this.isBrowser) {
      return (localStorage.getItem('khelpdesk_lang') as Lang) || 'pt';
    }
    return 'pt';
  }

  setLang(newLang: Lang): void {
    this.lang.set(newLang);
    if (this.isBrowser) {
      localStorage.setItem('khelpdesk_lang', newLang);
    }
  }

  toggleLang(): void {
    this.setLang(this.lang() === 'pt' ? 'en' : 'pt');
  }

  t(key: string): string {
    const dict = TRANSLATIONS[this.lang()];
    return dict[key] ?? key;
  }

  showToast(type: 'success' | 'error' | 'info', keyOrMessage: string, extraText = ''): void {
    const translated = this.t(keyOrMessage);
    const text = extraText ? `${translated} ${extraText}` : translated;
    const id = this.nextToastId++;

    this.toasts.update((list) => [...list, { id, type, text }]);

    setTimeout(() => {
      this.dismissToast(id);
    }, 4500);
  }

  dismissToast(id: number): void {
    this.toasts.update((list) => list.filter((t) => t.id !== id));
  }

  beginRequest(): void {
    this.activeRequests.update((n) => n + 1);
  }

  endRequest(): void {
    this.activeRequests.update((n) => Math.max(0, n - 1));
  }
}