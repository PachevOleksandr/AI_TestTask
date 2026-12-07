import { Component } from '@angular/core';

@Component({
  selector: 'app-workspace',
  standalone: true,
  template: `
    <section class="welcome" aria-labelledby="workspace-title">
      <p class="eyebrow">CLAIMS OPERATIONS</p>
      <h1 id="workspace-title">A clearer view of every claim.</h1>
      <p class="intro">Your claims workspace is ready. Sign in with a test role to continue.</p>
      <div class="workspace-note">
        <span class="note-mark" aria-hidden="true">N</span>
        <div>
          <strong>Northstar Claims</strong>
          <p>One place to review new losses, decisions, and claim activity.</p>
        </div>
      </div>
    </section>
  `,
  styles: `
    :host {
      display: block;
    }
    .welcome {
      max-width: 57rem;
      padding: clamp(2rem, 6vw, 5rem) 0;
    }
    .eyebrow {
      color: #347b79;
      font-size: 0.75rem;
      font-weight: 700;
      letter-spacing: 0.14em;
    }
    h1 {
      max-width: 42rem;
      margin: 1rem 0;
      color: #15333d;
      font-size: clamp(2.2rem, 5vw, 4.25rem);
      line-height: 1.06;
      letter-spacing: -0.045em;
    }
    .intro {
      max-width: 36rem;
      color: #526a70;
      font-size: 1.1rem;
      line-height: 1.7;
    }
    .workspace-note {
      display: flex;
      align-items: flex-start;
      gap: 1rem;
      max-width: 34rem;
      margin-top: 3rem;
      padding: 1.25rem;
      border: 1px solid #d8e3e1;
      border-radius: 0.75rem;
      background: #fff;
    }
    .note-mark {
      display: grid;
      width: 2.5rem;
      height: 2.5rem;
      flex: 0 0 auto;
      place-items: center;
      border-radius: 0.55rem;
      background: #e4f2ef;
      color: #276c68;
      font-weight: 700;
    }
    .workspace-note strong {
      color: #17333d;
    }
    .workspace-note p {
      margin: 0.35rem 0 0;
      color: #61777c;
      line-height: 1.5;
    }
    @media (max-width: 40rem) {
      .welcome {
        padding-top: 2rem;
      }
      .workspace-note {
        margin-top: 2rem;
      }
    }
  `,
})
export class WorkspaceComponent {}
