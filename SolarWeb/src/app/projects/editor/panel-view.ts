import { Area } from './geometry';

/** A panel as both views show it. Only panels with a known panel type are shown. */
export interface PanelView {
  /** Index in the project, also in the messages of the backend. */
  readonly index: number;
  readonly roofFaceId: string;
  readonly panelTypeName: string;
  readonly area: Area;
  /** Overlaps another panel or is not completely on its roof face: the backend rejects it. */
  readonly conflict: boolean;
}
