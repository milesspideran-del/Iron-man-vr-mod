import type { SuitConfig } from '../lib/modData';

interface ArmorSchematicProps {
  config: SuitConfig;
}

export function ArmorSchematic({ config }: ArmorSchematicProps) {
  const glowRadius = Math.max(4, Math.min(20, config.emissionIntensity * 3.1));
  const sheenOpacity = Math.max(0.08, Math.min(0.65, config.metallic * 0.42 + config.smoothness * 0.28));
  const specHighlight = Math.max(0.12, Math.min(0.85, config.smoothness * 0.85));

  const leftArmColor = config.leftArmColor || config.armsColor || config.primaryColor;
  const rightArmColor = config.rightArmColor || config.armsColor || config.primaryColor;
  const leftGauntletColor = config.leftGauntletColor || config.secondaryColor;
  const rightGauntletColor = config.rightGauntletColor || config.secondaryColor;
  const torsoColor = config.torsoColor || config.primaryColor;
  const helmetColor = config.helmetColor || config.primaryColor;
  const trimColor = config.trimColor || config.secondaryColor;
  const undersuitColor = config.undersuitColor || '#7C3AED';
  const lightsColor = config.lightsColor || config.repulsorColor;

  return (
    <div className="relative flex flex-col items-center justify-between overflow-hidden rounded-lg border border-[#3B4A59] bg-gradient-to-b from-[#17202A] via-[#0E151D] to-[#111821] p-4 sm:p-5 h-full">
      {/* Subtle cylindrical chamber spotlight beam */}
      <div
        aria-hidden="true"
        className="pointer-events-none absolute inset-x-6 top-6 bottom-8 rounded-full opacity-55"
        style={{
          background:
            'linear-gradient(180deg, rgba(226,232,240,0.16) 0%, rgba(148,163,184,0.06) 28%, rgba(15,23,42,0.02) 72%, rgba(232,185,85,0.18) 100%)',
        }}
      />

      {/* Overhead light ring */}
      <div
        aria-hidden="true"
        className="relative z-10 w-[82%] max-w-[300px] h-5 rounded-full border border-white/30 bg-gradient-to-b from-white/50 via-[#DCE6F2]/25 to-transparent shadow-[0_0_28px_rgba(226,232,240,0.35)]"
      />

      <div className="relative z-10 my-1 flex w-full flex-1 items-center justify-center">
        <svg
          viewBox="0 0 420 460"
          className="w-full max-w-[320px] h-auto select-none"
          role="img"
          aria-label={`Live armor color preview for ${config.presetName}`}
        >
          <defs>
            <radialGradient id="studio-backdrop" cx="50%" cy="42%" r="55%">
              <stop offset="0%" stopColor={config.arcReactorColor} stopOpacity={Math.min(0.24, config.emissionIntensity * 0.04)} />
              <stop offset="60%" stopColor="#1B2230" stopOpacity="0.22" />
              <stop offset="100%" stopColor="#0E151D" stopOpacity="0" />
            </radialGradient>

            <linearGradient id="armor-torso-grad" x1="15%" y1="0%" x2="85%" y2="100%">
              <stop offset="0%" stopColor={torsoColor} />
              <stop offset="48%" stopColor={torsoColor} />
              <stop offset="100%" stopColor="#090C11" stopOpacity="0.92" />
            </linearGradient>

            <linearGradient id="armor-helmet-grad" x1="15%" y1="0%" x2="85%" y2="100%">
              <stop offset="0%" stopColor={helmetColor} />
              <stop offset="48%" stopColor={helmetColor} />
              <stop offset="100%" stopColor="#090C11" stopOpacity="0.92" />
            </linearGradient>

            <linearGradient id="armor-left-arm-grad" x1="15%" y1="0%" x2="85%" y2="100%">
              <stop offset="0%" stopColor={leftArmColor} />
              <stop offset="48%" stopColor={leftArmColor} />
              <stop offset="100%" stopColor="#090C11" stopOpacity="0.92" />
            </linearGradient>

            <linearGradient id="armor-right-arm-grad" x1="15%" y1="0%" x2="85%" y2="100%">
              <stop offset="0%" stopColor={rightArmColor} />
              <stop offset="48%" stopColor={rightArmColor} />
              <stop offset="100%" stopColor="#090C11" stopOpacity="0.92" />
            </linearGradient>

            <linearGradient id="armor-secondary-grad" x1="0%" y1="0%" x2="100%" y2="100%">
              <stop offset="0%" stopColor={trimColor} />
              <stop offset="55%" stopColor={trimColor} />
              <stop offset="100%" stopColor="#181512" stopOpacity="0.88" />
            </linearGradient>

            <linearGradient id="metallic-sheen" x1="0%" y1="0%" x2="100%" y2="30%">
              <stop offset="0%" stopColor="#FFFFFF" stopOpacity="0" />
              <stop offset="40%" stopColor="#FFFFFF" stopOpacity={sheenOpacity} />
              <stop offset="52%" stopColor="#FFFFFF" stopOpacity={specHighlight * 0.45} />
              <stop offset="100%" stopColor="#FFFFFF" stopOpacity="0" />
            </linearGradient>

            <radialGradient id="arc-glow-grad" cx="50%" cy="50%" r="50%">
              <stop offset="0%" stopColor="#FFFFFF" />
              <stop offset="35%" stopColor={config.arcReactorColor} />
              <stop offset="100%" stopColor={config.arcReactorColor} stopOpacity="0" />
            </radialGradient>

            <radialGradient id="repulsor-glow-grad" cx="50%" cy="50%" r="50%">
              <stop offset="0%" stopColor="#FFFFFF" />
              <stop offset="40%" stopColor={config.repulsorColor} />
              <stop offset="100%" stopColor={config.repulsorColor} stopOpacity="0" />
            </radialGradient>

            <filter id="soft-glow" x="-60%" y="-60%" width="220%" height="220%">
              <feGaussianBlur stdDeviation={glowRadius * 0.45} result="blur" />
              <feMerge>
                <feMergeNode in="blur" />
                <feMergeNode in="SourceGraphic" />
              </feMerge>
            </filter>
          </defs>

          <circle cx="210" cy="215" r="195" fill="url(#studio-backdrop)" />

          {/* Shoulders / Pauldrons */}
          <path
            d="M118 164 L54 188 L36 244 L56 268 L96 244 L118 214 Z"
            fill="url(#armor-left-arm-grad)"
            stroke="#0A0D12"
            strokeWidth="2.5"
            strokeLinejoin="round"
          />
          <path
            d="M302 164 L366 188 L384 244 L364 268 L324 244 L302 214 Z"
            fill="url(#armor-right-arm-grad)"
            stroke="#0A0D12"
            strokeWidth="2.5"
            strokeLinejoin="round"
          />

          {/* Secondary shoulder trim */}
          <path
            d="M108 176 L62 195 L50 232 L78 218 L112 200 Z"
            fill="url(#armor-secondary-grad)"
            stroke="#0A0D12"
            strokeWidth="1.5"
            opacity="0.92"
          />
          <path
            d="M312 176 L358 195 L370 232 L342 218 L308 200 Z"
            fill="url(#armor-secondary-grad)"
            stroke="#0A0D12"
            strokeWidth="1.5"
            opacity="0.92"
          />

          {/* Forearm gauntlets (independently colored from upper arms) */}
          <path
            d="M52 268 L44 336 L74 348 L96 264 Z"
            fill={leftGauntletColor}
            stroke="#0A0D12"
            strokeWidth="2"
          />
          <path
            d="M368 268 L376 336 L346 348 L324 264 Z"
            fill={rightGauntletColor}
            stroke="#0A0D12"
            strokeWidth="2"
          />

          {/* Torso / Upper chest base */}
          <path
            d="M116 154 L152 138 L268 138 L304 154 L318 228 L294 332 L262 396 L158 396 L126 332 L102 228 Z"
            fill="url(#armor-torso-grad)"
            stroke="#0A0D12"
            strokeWidth="2.5"
            strokeLinejoin="round"
          />

          {/* Metallic sheen sweep over torso */}
          <path
            d="M116 154 L152 138 L268 138 L304 154 L318 228 L294 332 L262 396 L158 396 L126 332 L102 228 Z"
            fill="url(#metallic-sheen)"
          />

          {/* Collar / Trapezoid armor */}
          <path
            d="M148 138 L174 126 L246 126 L272 138 L254 166 L166 166 Z"
            fill="url(#armor-secondary-grad)"
            stroke="#0A0D12"
            strokeWidth="2"
          />

          {/* Undersuit / flexible bodysuit joints (collar, underarms, rib seams) */}
          <path
            d="M174 126 L164 154 L256 154 L246 126 Z"
            fill={undersuitColor}
            stroke="#0A0D12"
            strokeWidth="1.5"
          />
          <path
            d="M96 244 L118 214 L114 262 Z"
            fill={undersuitColor}
            stroke="#0A0D12"
            strokeWidth="1.2"
          />
          <path
            d="M324 244 L302 214 L306 262 Z"
            fill={undersuitColor}
            stroke="#0A0D12"
            strokeWidth="1.2"
          />
          <path
            d="M112 246 L142 308 L126 332 L102 228 Z"
            fill={undersuitColor}
            opacity="0.85"
          />
          <path
            d="M308 246 L278 308 L294 332 L318 228 Z"
            fill={undersuitColor}
            opacity="0.85"
          />

          {/* Chest pec plates */}
          <path
            d="M116 176 L176 178 L188 214 L156 262 L112 246 L106 206 Z"
            fill={torsoColor}
            stroke="#0A0D12"
            strokeWidth="2"
          />
          <path
            d="M304 176 L244 178 L232 214 L264 262 L308 246 L314 206 Z"
            fill={torsoColor}
            stroke="#0A0D12"
            strokeWidth="2"
          />
          <path
            d="M116 176 L176 178 L188 214 L156 262 L112 246 L106 206 Z"
            fill="url(#metallic-sheen)"
            opacity="0.7"
          />
          <path
            d="M304 176 L244 178 L232 214 L264 262 L308 246 L314 206 Z"
            fill="url(#metallic-sheen)"
            opacity="0.55"
          />

          {/* Glowing neon accent lights & seam lines */}
          <g filter="url(#soft-glow)">
            <path
              d="M122 186 L170 188 L152 236"
              fill="none"
              stroke={lightsColor}
              strokeWidth="2.5"
              strokeLinecap="round"
              opacity="0.95"
            />
            <path
              d="M298 186 L250 188 L268 236"
              fill="none"
              stroke={lightsColor}
              strokeWidth="2.5"
              strokeLinecap="round"
              opacity="0.95"
            />
            <line x1="58" y1="210" x2="88" y2="228" stroke={lightsColor} strokeWidth="2" strokeLinecap="round" opacity="0.9" />
            <line x1="362" y1="210" x2="332" y2="228" stroke={lightsColor} strokeWidth="2" strokeLinecap="round" opacity="0.9" />
            <line x1="52" y1="300" x2="72" y2="320" stroke={lightsColor} strokeWidth="2" strokeLinecap="round" opacity="0.85" />
            <line x1="368" y1="300" x2="348" y2="320" stroke={lightsColor} strokeWidth="2" strokeLinecap="round" opacity="0.85" />
          </g>

          {/* Rib & abdominal secondary segments */}
          <path
            d="M148 278 L184 286 L180 318 L142 308 Z"
            fill="url(#armor-secondary-grad)"
            stroke="#0A0D12"
            strokeWidth="1.75"
          />
          <path
            d="M272 278 L236 286 L240 318 L278 308 Z"
            fill="url(#armor-secondary-grad)"
            stroke="#0A0D12"
            strokeWidth="1.75"
          />
          <path
            d="M150 326 L186 334 L184 364 L154 356 Z"
            fill="url(#armor-secondary-grad)"
            stroke="#0A0D12"
            strokeWidth="1.75"
          />
          <path
            d="M270 326 L234 334 L236 364 L266 356 Z"
            fill="url(#armor-secondary-grad)"
            stroke="#0A0D12"
            strokeWidth="1.75"
          />
          <path
            d="M192 288 L228 288 L232 384 L188 384 Z"
            fill={torsoColor}
            stroke="#0A0D12"
            strokeWidth="2"
          />

          {/* Arc Reactor housing */}
          <polygon
            points="178,196 242,196 254,218 228,266 192,266 166,218"
            fill="#10141C"
            stroke={config.secondaryColor}
            strokeWidth="3"
            strokeLinejoin="round"
          />
          <circle cx="210" cy="226" r="34" fill="url(#arc-glow-grad)" opacity="0.65" />
          <polygon
            points="188,205 232,205 239,219 221,252 199,252 181,219"
            fill={config.arcReactorColor}
            filter="url(#soft-glow)"
          />
          <polygon
            points="196,212 224,212 229,220 217,242 203,242 191,220"
            fill="#FFFFFF"
            opacity="0.88"
          />

          {/* Helmet dome */}
          <path
            d="M168 62 C168 34 188 22 210 22 C232 22 252 34 252 62 L256 106 C256 130 236 146 210 146 C184 146 164 130 164 106 Z"
            fill="url(#armor-helmet-grad)"
            stroke="#0A0D12"
            strokeWidth="2.5"
          />
          <path
            d="M168 62 C168 34 188 22 210 22 C232 22 252 34 252 62 L256 106 C256 130 236 146 210 146 C184 146 164 130 164 106 Z"
            fill="url(#metallic-sheen)"
          />

          {/* Helmet Faceplate */}
          <path
            d="M179 62 L195 54 L225 54 L241 62 L244 88 L234 114 L236 132 L219 144 L201 144 L184 132 L186 114 L176 88 Z"
            fill="url(#armor-secondary-grad)"
            stroke="#0A0D12"
            strokeWidth="2"
            strokeLinejoin="round"
          />
          <path
            d="M180 76 L202 82 L218 82 L240 76"
            fill="none"
            stroke="#0A0D12"
            strokeWidth="1.75"
          />
          <path d="M196 124 L224 124 L220 128 L200 128 Z" fill="#121620" />

          {/* Helmet Visor / Eyes */}
          <g filter="url(#soft-glow)">
            <polygon points="184,88 205,91 203,97 183,95" fill={config.visorColor} />
            <polygon points="236,88 215,91 217,97 237,95" fill={config.visorColor} />
          </g>

          {/* Left & Right Repulsor palm indicators */}
          <g>
            <circle cx="58" cy="398" r="24" fill="#10141C" stroke={leftArmColor} strokeWidth="3" />
            <circle cx="58" cy="398" r="20" fill="url(#repulsor-glow-grad)" opacity="0.7" />
            <circle cx="58" cy="398" r="9.5" fill={config.repulsorColor} filter="url(#soft-glow)" />
            <circle cx="58" cy="398" r="5" fill="#FFFFFF" opacity="0.9" />
            <text x="58" y="438" textAnchor="middle" fill="#8A94A6" fontSize="10" fontFamily="JetBrains Mono, monospace">
              REPULSOR L
            </text>
          </g>

          <g>
            <circle cx="362" cy="398" r="24" fill="#10141C" stroke={rightArmColor} strokeWidth="3" />
            <circle cx="362" cy="398" r="20" fill="url(#repulsor-glow-grad)" opacity="0.7" />
            <circle cx="362" cy="398" r="9.5" fill={config.repulsorColor} filter="url(#soft-glow)" />
            <circle cx="362" cy="398" r="5" fill="#FFFFFF" opacity="0.9" />
            <text x="362" y="438" textAnchor="middle" fill="#8A94A6" fontSize="10" fontFamily="JetBrains Mono, monospace">
              REPULSOR R
            </text>
          </g>
        </svg>
      </div>

      {/* Glowing floor turntable platform ring */}
      <div
        aria-hidden="true"
        className="relative z-10 w-[86%] max-w-[320px] h-7 rounded-full border border-[#F5E1A4]/45 bg-gradient-to-t from-[#E8B955]/35 via-[#F5E1A4]/20 to-transparent shadow-[0_0_32px_rgba(232,185,85,0.45)]"
      />

      <div className="relative z-10 mt-3 w-full flex items-center justify-between text-[11px] font-mono text-[#9EB0C4] tabular-nums">
        <span className="truncate font-semibold tracking-wider text-[#E8B955] uppercase">{config.presetName}</span>
        <span>
          M {config.metallic.toFixed(2)} · S {config.smoothness.toFixed(2)} · E {config.emissionIntensity.toFixed(1)}×
        </span>
      </div>
    </div>
  );
}
