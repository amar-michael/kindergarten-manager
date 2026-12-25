import { AfterViewInit, Component, ElementRef, output, signal, viewChild } from '@angular/core';

/**
 * A box to sign in with a finger, a pen or the mouse. The signature is given as a
 * PNG picture ("data:image/png;base64,...").
 */
@Component({
  selector: 'app-signature-pad',
  template: `
    <div class="signature-box">
      <canvas #canvas aria-label="מסגרת חתימה: חתמו כאן עם האצבע או העכבר"
              (pointerdown)="start($event)" (pointermove)="move($event)" (pointerup)="end()" (pointerleave)="end()"></canvas>
      @if (empty()) { <span class="signature-hint">חתמו כאן</span> }
    </div>
    <button type="button" class="btn btn-sm btn-link px-0" (click)="clear()" [disabled]="empty()">ניקוי החתימה</button>
  `,
  styles: `
    .signature-box { position: relative; border: 2px dashed var(--theme-300, #d8c38f); border-radius: 0.5rem; background: #fff; }
    canvas { display: block; width: 100%; height: 180px; touch-action: none; cursor: crosshair; }
    .signature-hint { position: absolute; inset: 0; display: grid; place-items: center; color: #aaa; pointer-events: none; }
  `,
})
export class SignaturePad implements AfterViewInit {
  private readonly canvas = viewChild.required<ElementRef<HTMLCanvasElement>>('canvas');
  readonly changed = output<string | null>();
  protected readonly empty = signal(true);
  private drawing = false;
  private context!: CanvasRenderingContext2D;

  ngAfterViewInit(): void {
    const canvas = this.canvas().nativeElement;
    const ratio = Math.min(window.devicePixelRatio || 1, 2);
    canvas.width = canvas.offsetWidth * ratio;
    canvas.height = canvas.offsetHeight * ratio;
    this.context = canvas.getContext('2d')!;
    this.context.scale(ratio, ratio);
    this.context.lineWidth = 2.2;
    this.context.lineCap = 'round';
    this.context.lineJoin = 'round';
    this.context.strokeStyle = '#1b2a4a';
  }

  protected start(e: PointerEvent): void {
    this.drawing = true;
    this.canvas().nativeElement.setPointerCapture(e.pointerId);
    this.context.beginPath();
    this.context.moveTo(e.offsetX, e.offsetY);
  }

  protected move(e: PointerEvent): void {
    if (!this.drawing) {
      return;
    }
    this.context.lineTo(e.offsetX, e.offsetY);
    this.context.stroke();
    this.empty.set(false);
  }

  protected end(): void {
    if (this.drawing) {
      this.drawing = false;
      this.changed.emit(this.empty() ? null : this.canvas().nativeElement.toDataURL('image/png'));
    }
  }

  clear(): void {
    const canvas = this.canvas().nativeElement;
    this.context.clearRect(0, 0, canvas.width, canvas.height);
    this.empty.set(true);
    this.changed.emit(null);
  }
}
