import React from "react";
import { Img, OffthreadVideo, interpolate, spring, staticFile, useCurrentFrame, useVideoConfig } from "remotion";
import { ExplainerScene, SceneEntity } from "../types";

function resolveMediaSrc(src: string): string {
  if (/^(https?:|data:|blob:)/i.test(src)) {
    return src;
  }
  return staticFile(src);
}

const EntityLayer: React.FC<{
  entity: SceneEntity;
  index: number;
  isPortrait: boolean;
}> = ({ entity, index, isPortrait }) => {
  const frame = useCurrentFrame();
  const { fps } = useVideoConfig();

  const delay = index * 8;
  const enter = spring({
    frame: Math.max(0, frame - delay),
    fps,
    config: { damping: 14, stiffness: 120, mass: 0.8 },
  });

  const baseScale = entity.scale ?? 1;
  const anim = entity.animation ?? "pop";

  let translateX = 0;
  let translateY = 0;
  let scale = baseScale;

  if (anim === "pop") {
    scale = baseScale * interpolate(enter, [0, 1], [0.4, 1]);
  } else if (anim === "slide-in") {
    const dir = entity.position === "left" ? -120 : 120;
    translateX = interpolate(enter, [0, 1], [dir, 0]);
  } else if (anim === "float") {
    translateY = Math.sin((frame + index * 18) / 14) * 10;
    scale = baseScale * interpolate(enter, [0, 1], [0.85, 1]);
  }

  const posStyle: React.CSSProperties =
    entity.position === "left"
      ? { left: isPortrait ? "6%" : "5%", bottom: isPortrait ? "24%" : "14%" }
      : entity.position === "center"
      ? { left: "50%", bottom: isPortrait ? "24%" : "16%", marginLeft: isPortrait ? -160 : -200 }
      : { right: isPortrait ? "6%" : "5%", bottom: isPortrait ? "24%" : "14%" };

  return (
    <div
      style={{
        position: "absolute",
        ...posStyle,
        width: isPortrait ? 320 : 400,
        height: isPortrait ? 320 : 400,
        zIndex: 3,
        pointerEvents: "none",
        opacity: enter,
        transform: `translate(${translateX}px, ${translateY}px) scale(${scale})`,
        filter: "drop-shadow(0 18px 32px rgba(0, 0, 0, 0.45))",
      }}
    >
      <Img
        src={resolveMediaSrc(entity.url)}
        delayRenderRetries={3}
        delayRenderTimeoutInMilliseconds={15000}
        style={{ width: "100%", height: "100%", objectFit: "contain" }}
      />
    </div>
  );
};

export const SceneMedia: React.FC<{
  scene: ExplainerScene;
  isPortrait?: boolean;
  durationInFrames?: number;
  sceneIndex?: number;
}> = ({ scene, isPortrait = false, durationInFrames = 150, sceneIndex = 0 }) => {
  const frame = useCurrentFrame();
  const motionMode = sceneIndex % 4;
  const zoom =
    motionMode === 0
      ? interpolate(frame, [0, durationInFrames], [1, 1.12], { extrapolateLeft: "clamp", extrapolateRight: "clamp" })
      : motionMode === 1
      ? interpolate(frame, [0, durationInFrames], [1.12, 1.02], { extrapolateLeft: "clamp", extrapolateRight: "clamp" })
      : motionMode === 2
      ? interpolate(frame, [0, durationInFrames], [1.02, 1.1], { extrapolateLeft: "clamp", extrapolateRight: "clamp" })
      : interpolate(frame, [0, durationInFrames], [1.1, 1.0], { extrapolateLeft: "clamp", extrapolateRight: "clamp" });

  const panX =
    motionMode === 0
      ? interpolate(frame, [0, durationInFrames], [-1.5, 1.5], { extrapolateLeft: "clamp", extrapolateRight: "clamp" })
      : motionMode === 1
      ? interpolate(frame, [0, durationInFrames], [1.5, -1.5], { extrapolateLeft: "clamp", extrapolateRight: "clamp" })
      : 0;

  const panY =
    motionMode === 2
      ? interpolate(frame, [0, durationInFrames], [1.2, -1.2], { extrapolateLeft: "clamp", extrapolateRight: "clamp" })
      : motionMode === 3
      ? interpolate(frame, [0, durationInFrames], [-1.2, 1.2], { extrapolateLeft: "clamp", extrapolateRight: "clamp" })
      : 0;

  const split = scene.layout === "split-image";
  const hasEntities = (scene.entities?.length ?? 0) > 0;
  const isStory = scene.category === "story";

  if (!scene.imageUrl && !scene.videoUrl && !hasEntities) return null;

  return (
    <>
      {(scene.imageUrl || scene.videoUrl) && (
        <div
          style={{
            position: "absolute",
            inset: split ? "12% 50% 12% 5%" : 0,
            overflow: "hidden",
            borderRadius: split ? 24 : 0,
            zIndex: split ? 1 : 0,
          }}
        >
          {scene.imageUrl ? (
            <Img
              src={resolveMediaSrc(scene.imageUrl)}
              delayRenderRetries={3}
              delayRenderTimeoutInMilliseconds={15000}
              style={{
                width: "100%",
                height: "100%",
                objectFit: "cover",
                transform: `scale(${zoom}) translate(${panX}%, ${panY}%)`,
              }}
            />
          ) : (
            <OffthreadVideo
              src={resolveMediaSrc(scene.videoUrl as string)}
              delayRenderRetries={3}
              delayRenderTimeoutInMilliseconds={15000}
              style={{
                width: "100%",
                height: "100%",
                objectFit: "cover",
                transform: `scale(${zoom}) translate(${panX}%, ${panY}%)`,
              }}
            />
          )}
          <div
            style={{
              position: "absolute",
              inset: 0,
              background: split
                ? "linear-gradient(90deg, rgba(0,0,0,0.15), rgba(0,0,0,0.55))"
                : isStory
                ? "linear-gradient(180deg, rgba(0,0,0,0.04) 45%, rgba(0,0,0,0.72) 100%)"
                : "linear-gradient(180deg, rgba(0,0,0,0.12) 35%, rgba(0,0,0,0.82) 100%)",
              pointerEvents: "none",
            }}
          />
        </div>
      )}
      {scene.entities?.map((entity, idx) => (
        <EntityLayer key={`${entity.url}-${idx}`} entity={entity} index={idx} isPortrait={isPortrait} />
      ))}
    </>
  );
};
