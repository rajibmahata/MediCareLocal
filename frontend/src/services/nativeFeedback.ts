/**
 * Native Haptic & Audio Synthesis Engine for Native App Feel
 */

class NativeFeedbackService {
  private audioCtx: AudioContext | null = null;
  private isSoundEnabled = true;
  private isHapticsEnabled = true;

  constructor() {
    // AudioContext will be initialized on first user gesture
  }

  private getAudioContext(): AudioContext | null {
    if (typeof window === 'undefined') return null;
    if (!this.audioCtx) {
      const AudioCtxClass = window.AudioContext || (window as any).webkitAudioContext;
      if (AudioCtxClass) {
        this.audioCtx = new AudioCtxClass();
      }
    }
    if (this.audioCtx && this.audioCtx.state === 'suspended') {
      this.audioCtx.resume().catch(() => {});
    }
    return this.audioCtx;
  }

  public vibrate(pattern: number | number[] = 15): void {
    if (!this.isHapticsEnabled) return;
    if (typeof navigator !== 'undefined' && 'vibrate' in navigator) {
      try {
        navigator.vibrate(pattern);
      } catch (e) {
        // Ignored if device does not support or policy blocks
      }
    }
  }

  public tap(): void {
    this.vibrate(10);
    this.playTone(600, 'sine', 0.04, 0.05);
  }

  public success(): void {
    this.vibrate([20, 40, 30]);
    this.playArpeggio([523.25, 659.25, 783.99, 1046.5]); // C5, E5, G5, C6
  }

  public warning(): void {
    this.vibrate([40, 50, 40]);
    this.playTone(350, 'triangle', 0.15, 0.08);
  }

  public error(): void {
    this.vibrate([60, 60, 90]);
    this.playTone(220, 'sawtooth', 0.2, 0.1);
  }

  public syncComplete(): void {
    this.vibrate([15, 30, 25]);
    this.playArpeggio([440, 554.37, 659.25, 880]); // A4, C#5, E5, A5
  }

  private playTone(freq: number, type: OscillatorType, duration: number, volume = 0.05): void {
    if (!this.isSoundEnabled) return;
    const ctx = this.getAudioContext();
    if (!ctx) return;

    try {
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();

      osc.type = type;
      osc.frequency.setValueAtTime(freq, ctx.currentTime);

      gain.gain.setValueAtTime(volume, ctx.currentTime);
      gain.gain.exponentialRampToValueAtTime(0.0001, ctx.currentTime + duration);

      osc.connect(gain);
      gain.connect(ctx.destination);

      osc.start();
      osc.stop(ctx.currentTime + duration);
    } catch (e) {
      // Audio playback failed or blocked
    }
  }

  private playArpeggio(tones: number[]): void {
    if (!this.isSoundEnabled) return;
    const ctx = this.getAudioContext();
    if (!ctx) return;

    try {
      tones.forEach((freq, idx) => {
        const startTime = ctx.currentTime + idx * 0.07;
        const osc = ctx.createOscillator();
        const gain = ctx.createGain();

        osc.type = 'sine';
        osc.frequency.setValueAtTime(freq, startTime);

        gain.gain.setValueAtTime(0.06, startTime);
        gain.gain.exponentialRampToValueAtTime(0.0001, startTime + 0.18);

        osc.connect(gain);
        gain.connect(ctx.destination);

        osc.start(startTime);
        osc.stop(startTime + 0.18);
      });
    } catch (e) {}
  }

  public toggleSound(): boolean {
    this.isSoundEnabled = !this.isSoundEnabled;
    return this.isSoundEnabled;
  }

  public toggleHaptics(): boolean {
    this.isHapticsEnabled = !this.isHapticsEnabled;
    return this.isHapticsEnabled;
  }
}

export const nativeFeedback = new NativeFeedbackService();
