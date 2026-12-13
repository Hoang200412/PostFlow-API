import React from "react";
import { useCurrentFrame, useVideoConfig, spring, interpolate, Img } from "remotion";
import { ExplainerScene } from "../types";
import { TechVisualIcon } from "../components/TechVisualIcon";
import { useStyle } from "../themeContext";
import { paletteTone } from "../themes";

export const HeroScene: React.FC<{ scene: ExplainerScene; isPortrait?: boolean }> = ({
  scene,
  isPortrait = false,
}) => {
  const frame = useCurrentFrame();
  const { fps } = useVideoConfig();
  const theme = useStyle();
  const tone = paletteTone(theme);

  const iconProgress = spring({
    frame,
    fps,
    config: { damping: 12, stiffness: 100 },
  });

  const titleProgress = spring({
    frame: frame - 10,
    fps,
    config: { damping: 14, stiffness: 90 },
  });

  const subtitleProgress = spring({
    frame: frame - 20,
    fps,
    config: { damping: 14, stiffness: 90 },
  });

  const badgeScale = spring({
    frame: frame - 3,
    fps,
    config: { damping: 12, stiffness: 120 },
  });

  const leftTagFloat = interpolate(Math.sin(frame / 20), [-1, 1], [-6, 6]);
  const rightTagFloat = interpolate(Math.cos(frame / 22), [-1, 1], [-6, 6]);

  const categoryIcon = scene.category === "ads" ? "target" : scene.category === "story" ? "sparkles" : "boxes";
  const iconName = scene.visualIcon || scene.icon || categoryIcon;
  const primaryCol = theme.palette.primary;
  const accentCol = theme.palette.accent;
  const defaultTags = ["⚡ NỘI DUNG CỐT LÕI", "🛡️ DỄ HIỂU, DỄ NHỚ"];

  const tags = scene.tags && scene.tags.length >= 2 ? scene.tags : defaultTags;
  const leftTag = tags[0];
  const rightTag = tags[1];

  const badgeText = scene.tags && scene.tags.length > 0 ? scene.tags[0] : "";

  // Với chủ đề Kể chuyện có ảnh minh họa toàn cảnh, không vẽ icon/thẻ che giữa nhân vật
  if (scene.category === "story" && scene.imageUrl) {
    return (
      <div
        style={{
          display: "flex",
          flexDirection: "column",
          alignItems: "center",
          justifyContent: "flex-end",
          height: "100%",
          textAlign: "center",
          padding: isPortrait ? "0 36px 26%" : "0 80px 15%",
          fontFamily: theme.fonts.body,
          position: "relative",
        }}
      >
        {badgeText && (
          <div
            style={{
              transform: `scale(${Math.max(0, badgeScale)})`,
              opacity: Math.max(0, badgeScale),
              backgroundColor: "rgba(15, 23, 42, 0.55)",
              backdropFilter: "blur(6px)",
              border: `1px solid ${primaryCol}88`,
              padding: "5px 16px",
              borderRadius: 999,
              color: "#ffffff",
              fontSize: isPortrait ? 14 : 13,
              fontWeight: 700,
              letterSpacing: "0.08em",
              textTransform: "uppercase",
              marginBottom: 12,
            }}
          >
            {badgeText}
          </div>
        )}
        <h1
          style={{
            fontSize: isPortrait ? 38 : 44,
            fontWeight: 800,
            lineHeight: 1.2,
            color: "#ffffff",
            fontFamily: theme.fonts.heading,
            maxWidth: isPortrait ? 780 : 1080,
            margin: 0,
            opacity: Math.max(0, titleProgress),
            transform: `translateY(${interpolate(Math.max(0, titleProgress), [0, 1], [20, 0])}px)`,
            textShadow: "0 4px 20px rgba(0, 0, 0, 0.85)",
          }}
        >
          {scene.title}
        </h1>
        {scene.subtitle && (
          <p
            style={{
              fontSize: isPortrait ? 20 : 19,
              fontWeight: 500,
              lineHeight: 1.45,
              color: "rgba(255, 255, 255, 0.9)",
              maxWidth: isPortrait ? 720 : 880,
              marginTop: 8,
              opacity: Math.max(0, subtitleProgress),
              textShadow: "0 2px 12px rgba(0, 0, 0, 0.85)",
            }}
          >
            {scene.subtitle}
          </p>
        )}
      </div>
    );
  }

  return (
    <div
      style={{
        display: "flex",
        flexDirection: "column",
        alignItems: "center",
        justifyContent: "center",
        height: "100%",
        textAlign: "center",
        padding: isPortrait ? "0 40px" : "0 80px",
        fontFamily: theme.fonts.body,
        position: "relative",
      }}
    >
      {/* Category Badge */}
      {badgeText && <div
        style={{
          transform: `scale(${Math.max(0, badgeScale)})`,
          opacity: Math.max(0, badgeScale),
          backgroundColor: `${primaryCol}25`,
          border: `1px solid ${primaryCol}66`,
          padding: "8px 24px",
          borderRadius: 30,
          color: primaryCol,
          fontSize: isPortrait ? 18 : 16,
          fontWeight: 700,
          letterSpacing: "0.12em",
          textTransform: "uppercase",
          marginBottom: 20,
          boxShadow: `0 0 25px ${primaryCol}35`,
        }}
      >
        {badgeText}
      </div>}

      {/* Visual Centerpiece: Animated 3D Glowing Tech Icon or Image */}
      {scene.imageUrl ? (
        <div
          style={{
            marginBottom: 24,
            width: isPortrait ? 260 : 320,
            height: isPortrait ? 160 : 190,
            borderRadius: 20,
            overflow: "hidden",
            border: `2px solid ${primaryCol}88`,
            boxShadow: `0 0 35px ${primaryCol}55`,
            transform: `scale(${Math.max(0, iconProgress)})`,
          }}
        >
          <Img
            src={scene.imageUrl}
            style={{
              width: "100%",
              height: "100%",
              objectFit: "cover",
              transform: `scale(${interpolate(frame, [0, 150], [1, 1.1])})`,
            }}
          />
        </div>
      ) : (
        <div
          style={{
            marginBottom: 20,
            transform: `scale(${Math.max(0, iconProgress)})`,
          }}
        >
          <TechVisualIcon
            name={iconName}
            iconSvg={scene.iconSvg}
            iconifyName={scene.iconifyName}
            size={isPortrait ? 88 : 100}
            primaryColor={primaryCol}
            accentColor={accentCol}
          />
        </div>
      )}

      {/* Floating Decorative Tags in Landscape */}
      {!isPortrait && (
        <>
          <div
            style={{
              position: "absolute",
              left: "10%",
              top: "42%",
              transform: `translateY(${leftTagFloat}px)`,
              backgroundColor: tone.chipBg,
              border: `1px solid ${primaryCol}55`,
              padding: "8px 18px",
              borderRadius: 14,
              color: theme.palette.primary,
              fontSize: 13,
              fontWeight: 700,
              letterSpacing: "0.05em",
              boxShadow: `0 8px 24px ${tone.shadow}, 0 0 15px ${primaryCol}22`,
            }}
          >
            {leftTag}
          </div>

          <div
            style={{
              position: "absolute",
              right: "10%",
              top: "42%",
              transform: `translateY(${rightTagFloat}px)`,
              backgroundColor: tone.chipBg,
              border: `1px solid ${accentCol}55`,
              padding: "8px 18px",
              borderRadius: 14,
              color: theme.palette.accent,
              fontSize: 13,
              fontWeight: 700,
              letterSpacing: "0.05em",
              boxShadow: `0 8px 24px ${tone.shadow}, 0 0 15px ${accentCol}22`,
            }}
          >
            {rightTag}
          </div>
        </>
      )}

      {/* Main Big Title */}
      <h1
        style={{
          fontSize: isPortrait ? 52 : 62,
          fontWeight: 900,
          lineHeight: 1.18,
          color: theme.palette.text,
          fontFamily: theme.fonts.heading,
          maxWidth: isPortrait ? 820 : 1200,
          margin: 0,
          opacity: Math.max(0, titleProgress),
          transform: `translateY(${interpolate(Math.max(0, titleProgress), [0, 1], [30, 0])}px)`,
          textShadow: `0 8px 28px ${tone.shadow}`,
        }}
      >
        {scene.title}
      </h1>

      {/* Subtitle / Description */}
      {scene.subtitle && (
        <p
          style={{
            fontSize: isPortrait ? 24 : 22,
            fontWeight: 400,
            lineHeight: 1.5,
            color: theme.palette.muted,
            maxWidth: isPortrait ? 740 : 920,
            marginTop: 18,
            opacity: Math.max(0, subtitleProgress),
            transform: `translateY(${interpolate(
              Math.max(0, subtitleProgress),
              [0, 1],
              [25, 0]
            )}px)`,
          }}
        >
          {scene.subtitle}
        </p>
      )}
    </div>
  );
};
