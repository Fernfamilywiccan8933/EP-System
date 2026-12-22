# Motion graphics and video exports

- Use GSAP (`gsap`, installed in `src/client`) for all timelines, kinetic typography, transitions, and motion graphics.
- Use `gsap.timeline()` for choreographed scenes. Keep animations deterministic so each frame renders consistently. Seed any random values.
- When asked to export a video, render the HTML/CSS/GSAP scene frame by frame using a headless browser, HyperFrames, or Remotion. Seek the paused timeline to `frameIndex / fps` before capturing each frame, then encode the frames to MP4 with FFmpeg.
