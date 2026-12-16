// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Voice activity of a running recording that also works with a quiet microphone. Speech starts at a level well above the noise
 * of the room, and once it was heard the level follows the loudest block of the recording, so a pause is measured against
 * this voice and not against a fixed loudness. Neither level is ever higher than the fixed one of a normal microphone nor lower
 * than a minimum. Below the fixed level two blocks in a row are needed to start speech, so a click does not start it. The noise is the
 * quietest pair of neighbouring blocks so far; blocks of pure zeros (a microphone that is still starting) do not count.
 * voiceAfterInterruption is the state of a recording that began by speaking over a reply: speech counts as heard, with the
 * fixed level.
 * @param state - The state after the previous block; RECORDING_VOICE_START before the first one
 * @param rms - Root mean square of the block
 * @param blockMs - Length of the block in milliseconds
 * @param activity - The voice activity that interrupted the reply
 */
import { VoiceActivity } from '../constants/assistant-speech.constants';
import { RecordingVoiceState } from '../models/speech/recording-voice-state.interface';
import { VoiceActivityState } from '../models/speech/voice-activity-state.interface';
import { nextVoiceActivity, VOICE_ACTIVITY_START } from './voice-activity.helper';

export const RECORDING_VOICE_START: RecordingVoiceState = {
  activity: VOICE_ACTIVITY_START,
  previousRms: 0,
  noiseFloor: Number.POSITIVE_INFINITY,
  loudestRms: 0,
};

export function nextRecordingVoice(state: RecordingVoiceState, rms: number, blockMs: number): RecordingVoiceState {
  const noiseFloor = rms > 0 && state.previousRms > 0 ? Math.min(state.noiseFloor, Math.max(state.previousRms, rms)) : state.noiseFloor;
  const loudestRms = Math.max(state.loudestRms, rms);
  const threshold = limited(state.activity.heard ? loudestRms * VoiceActivity.ONSET_PART_OF_LOUDEST : noiseFloor * VoiceActivity.ONSET_ABOVE_NOISE_FACTOR);
  const level = state.activity.heard || rms > VoiceActivity.ONSET_RMS ? rms : Math.min(state.previousRms, rms);
  return { activity: nextVoiceActivity(state.activity, level, threshold, blockMs), previousRms: rms, noiseFloor, loudestRms };
}

export function voiceAfterInterruption(activity: VoiceActivityState): RecordingVoiceState {
  return { ...RECORDING_VOICE_START, activity, loudestRms: VoiceActivity.ONSET_RMS / VoiceActivity.ONSET_PART_OF_LOUDEST };
}

function limited(threshold: number): number {
  return Math.min(VoiceActivity.ONSET_RMS, Math.max(VoiceActivity.MIN_ONSET_RMS, threshold));
}
