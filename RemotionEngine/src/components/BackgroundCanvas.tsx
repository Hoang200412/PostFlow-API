import React, { useMemo } from "react";
import { useCurrentFrame, interpolate } from "remotion";
import { useStyle } from "../themeContext";
import { isLightPack } from "../themes";

interface BackgroundCanvasProps {
  primaryColor?: string;
  accentColor?: string;
  style?: "aurora" | "dotgrid" | "paper" | "mesh" | "cybergrid" | "circuit" | "none";
}

export const BackgroundCanvas: React.FC<BackgroundCanvasProps> = ({
  primaryColor = "#3b82f6",
  accentColor = "#8b5cf6",
  style = "aurora",
}) => {
  const frame = useCurrentFrame();
  const pack = useStyle();
  const light = isLightPack(pack);
  const base = pack.palette.bg;
  // Light packs need softer color washes, otherwise the blobs look muddy.
  const blobAlpha = light ? "33" : "55";

  // Deterministic particles that drift upward slowly.
  const particles = useMemo(
    () =>
      Array.from({ length: 36 }).map((_, i) => ({
        id: i,
        x: (i * 23.7) % 100,
        y: (i * 37.3) % 100,
        size: (i % 3) + 2,
        speed: 0.25 + (i % 5) * 0.12,
        opacity: 0.18 + (i % 4) * 0.12,
      })),
    []
  );

  // Slowly drifting color blobs (aurora / mesh).
  const driftA = {
    x: 20 + Math.sin(frame / 90) * 10,
    y: 20 + Math.cos(frame / 110) * 8,
  };
  const driftB = {
    x: 80 + Math.cos(frame / 100) * 10,
    y: 72 + Math.sin(frame / 80) * 8,
  };
  const ambientPulse = interpolate(Math.sin(frame / 30), [-1, 1], [0.15, 0.3]);

  const backgrounds: Record<NonNullable<BackgroundCanvasProps["style"]>, string> = {
    aurora: `radial-gradient(circle at ${driftA.x}% ${driftA.y}%, ${primaryColor}${blobAlpha}, transparent 38%), radial-gradient(circle at ${driftB.x}% ${driftB.y}%, ${accentColor}${blobAlpha}, transparent 40%), ${base}`,
    mesh: `radial-gradient(circle at ${driftA.x}% ${driftA.y}%, ${primaryColor}${blobAlpha}, transparent 40%), radial-gradient(circle at ${driftB.x}% ${driftB.y}%, ${accentColor}${blobAlpha}, transparent 44%), ${base}`,
    dotgrid: `radial-gradient(circle at 50% 45%, ${primaryColor}22, transparent 50%), ${base}`,
    cybergrid: `radial-gradient(circle at 50% 30%, ${primaryColor}28, transparent 55%), radial-gradient(circle at ${driftB.x}% ${driftB.y}%, ${accentColor}20, transparent 48%), ${base}`,
    circuit: `radial-gradient(circle at ${driftA.x}% ${driftA.y}%, ${primaryColor}24, transparent 46%), radial-gradient(circle at 80% 80%, ${accentColor}22, transparent 45%), ${base}`,
    paper: `linear-gradient(135deg, ${base} 0%, ${light ? "#ede7d9" : base} 100%)`,
    none: base,
  };

  const dotColor = light ? "rgba(15, 23, 42, 0.10)" : "rgba(255, 255, 255, 0.08)";
  const gridLineColor = light ? "rgba(15, 23, 42, 0.07)" : `${primaryColor}1a`;
  const showParticles = style === "aurora" || style === "dotgrid" || style === "mesh" || style === "cybergrid" || style === "circuit";
  const particleColor = light ? primaryColor : "#ffffff";
  const scanlineY = (frame * 1.4) % 120;

  return (
    <div
      style={{
        position: "absolute",
        inset: 0,
        background: backgrounds[style],
        overflow: "hidden",
        zIndex: 0,
      }}
    >
      {(style === "aurora" || style === "mesh") && (
        <div
          style={{
            position: "absolute",
            inset: "-10%",
            background: `radial-gradient(ellipse at 50% 50%, ${primaryColor}35 0%, transparent 42%)`,
            opacity: ambientPulse,
            pointerEvents: "none",
          }}
        />
      )}
      {style === "dotgrid" && (
        <div
          style={{
            position: "absolute",
            inset: 0,
            backgroundImage: `radial-gradient(${dotColor} 1.5px, transparent 1.5px)`,
            backgroundSize: "32px 32px",
            backgroundPosition: `${(frame * 0.3) % 32}px ${(frame * 0.3) % 32}px`,
            opacity: 0.8,
            pointerEvents: "none",
          }}
        />
      )}
      {style === "cybergrid" && (
        <>
          <div
            style={{
              position: "absolute",
              inset: 0,
              backgroundImage: `linear-gradient(${gridLineColor} 1px, transparent 1px), linear-gradient(90deg, ${gridLineColor} 1px, transparent 1px)`,
              backgroundSize: "56px 56px",
              backgroundPosition: `0 ${(frame * 0.45) % 56}px`,
              pointerEvents: "none",
            }}
          />
          <div
            style={{
              position: "absolute",
              left: 0,
              right: 0,
              top: `${scanlineY - 10}%`,
              height: 120,
              background: `linear-gradient(180deg, transparent, ${primaryColor}18, transparent)`,
              pointerEvents: "none",
            }}
          />
        </>
      )}
      {style === "circuit" && (
        <svg
          viewBox="0 0 1920 1080"
          preserveAspectRatio="xMidYMid slice"
          style={{ position: "absolute", inset: 0, width: "100%", height: "100%", opacity: 0.35, pointerEvents: "none" }}
        >
          {[
            "M 0 220 H 420 L 500 300 H 920",
            "M 1920 340 H 1460 L 1380 260 H 980",
            "M 0 780 H 540 L 620 700 H 1120",
            "M 1920 860 H 1340 L 1260 780 H 860",
          ].map((d, idx) => (
            <path
              key={idx}
              d={d}
              fill="none"
              stroke={idx % 2 === 0 ? primaryColor : accentColor}
              strokeWidth="2.5"
              strokeDasharray="18 14"
              strokeDashoffset={-frame * (idx % 2 === 0 ? 2.2 : -1.8)}
            />
          ))}
        </svg>
      )}

      {/* Floating particles, rising slowly */}
      {showParticles &&
        particles.map((p) => {
          const yOffset = (((p.y - frame * p.speed * 0.06) % 100) + 100) % 100;
          const opacity = interpolate(
            Math.sin(frame * 0.05 + p.id),
            [-1, 1],
            [p.opacity * 0.4, p.opacity]
          );
          return (
            <div
              key={p.id}
              style={{
                position: "absolute",
                left: `${p.x}%`,
                top: `${yOffset}%`,
                width: p.size,
                height: p.size,
                borderRadius: "50%",
                backgroundColor: particleColor,
                opacity,
                boxShadow: `0 0 8px ${particleColor}`,
                pointerEvents: "none",
              }}
            />
          );
        })}

      {/* Vignette for depth */}
      <div
        style={{
          position: "absolute",
          inset: 0,
          background: `radial-gradient(ellipse at center, transparent 55%, ${
            light ? "rgba(15, 23, 42, 0.10)" : "rgba(0, 0, 0, 0.45)"
          } 100%)`,
          pointerEvents: "none",
        }}
      />
    </div>
  );
};
