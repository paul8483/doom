namespace Doom.Graphics
{
    /// Version of the Enhanced CPU transform pipeline. Bump whenever any
    /// transform changes output bytes: DeditherFilter, SuperXbrUpscaler,
    /// SharpenFilter, HeightMapGenerator, NormalMapGenerator,
    /// PaletteMipGenerator, AlphaBleedGuard, or the stage order in
    /// <see cref="EnhancedJobRunner"/>. Session/disk caches key on this value;
    /// stale packs must not be served after a pipeline change.
    public static class EnhancedPipelineVersion
    {
        // v6: EdgeMix 8× removed entirely (2026-08-08) — pickup/enemy/weapon
        // sprites render native in Enhanced; job kinds 4–6 no longer exist, so
        // old packs holding them must be discarded wholesale.
        // v7: world redraw seam (2026-08-23) — allowlisted wall textures build
        // their Enhanced albedo from Resources/EnhancedWorld redraws with
        // unquantized mips; packs must not serve stale Super-xBR results for
        // them. NOTE: every wave that adds redraw files must bump this again.
        // v8: wave 1 (2026-08-24) — 18 more redraws (COMP* family + AQCOMP01);
        // v7 packs hold Super-xBR output under those names.
        // v9: redraw level zero goes through SharpenFilter 0.5 like the sprite
        // 4× path — painted edges read soft in the texel-AA crossover zone.
        // v10: redraw mip levels >= 8px sharpen too — players see levels 1–2 at
        // normal wall distance and box-filtered downscales read blurry there.
        // v11: wave 2 (2026-08-24) — 15 more redraws (STARTAN/STARG/STARGR/
        // STARBR panel family + BRICK10/STONE/STONE2/STONE3 masonry); v10 packs
        // hold Super-xBR output under those names.
        // v12: wave 3 (2026-08-24) — 13 more redraws (BROWN rust-metal family
        // + GRAY concrete family; GRAY2/GRAY8/GRAYPOIS await a composition
        // re-roll); v11 packs hold Super-xBR output under those names.
        // v13: wave 4 (2026-08-24) — 23 more redraws (SHAWN2/SUPPORT*/METAL*
        // + door jambs, SLAD/NUKE walls, TEKWALL greebles, crates, big
        // doors); v12 packs hold Super-xBR output under those names.
        // v14: wave-4 tail (2026-08-24) — LITE5/LITEBLU4/LITE3 light strips
        // + the GRAY2/GRAY8/GRAYPOIS composition re-roll; v13 packs hold
        // Super-xBR output under those names.
        // v15: wave 5 (2026-08-25) — the lift set (PLAT1 + STEP2-6/STEPTOP);
        // v14 packs hold Super-xBR output under those names.
        // v16: wave 6 (2026-08-25) — every remaining door (BIGDOOR/AQDOOR
        // gates, small doors, exit airlock + EXIT signs, key-lock strips);
        // v15 packs hold Super-xBR output under those names.
        // v17: wave 7 (2026-08-25) — 53 rarities (hell stone/flesh, concrete/
        // brick, metal/moss/tech, wood/crates/lights); v16 packs hold
        // Super-xBR output under those names.
        // v18: ICKWALL2 composition re-roll (2026-08-25) — the last wave-7
        // debt; v17 packs hold Super-xBR output under that name.
        // v19: wave 8 set 1 (2026-08-25) — the aquatex metal family
        // (AQMETL plates/ribs + AQPANL06); v18 packs hold Super-xBR
        // output under those names.
        // v20: wave 8 set 2 (2026-08-25) — aquatex grates/pipes/hazard
        // (AQMETL15/20/21, AQPIPE05/14, AQSECT11); v19 packs hold
        // Super-xBR output under those names.
        // v21: wave 8 set 3 (2026-08-25) — aquatex concrete (AQCONC
        // panels/tiles/bands + the AQTRIM05 siding); v20 packs hold
        // Super-xBR output under those names.
        // v22: wave 8 set 4 (2026-08-25) — aquatex rust strips, supports
        // and the AQLITE18 flicker panel (its capsule grid is pinned to
        // the native cells); v21 packs hold Super-xBR output under those
        // names. Wave 8 complete: the AQ* core (15+ sidedefs) is covered.
        // v23: wave 9 set 1 (2026-08-25) — non-AQ organic/rock leftovers
        // (BROVINE, A-CAMO4, SP_ROCK1, ROCK5; A-VINE3/MC18 held back for
        // a green-identity re-roll); v22 packs hold Super-xBR output
        // under those names.
        // v24: wave 9 set 2 (2026-08-25) — SP_FACE2 hell skulls (the only
        // genuine redraw of the set; NUKESLAD/SLADSKUL/A-MARBLE/EGSUPRT3
        // came back as near-copies and await a re-roll); v23 packs hold
        // Super-xBR output under that name.
        // v25: wave 9 re-rolls (2026-08-26) — the green pair A-VINE3/MC18
        // and the anti-copy set NUKESLAD/A-MARBLE/EGSUPRT3 (SLADSKUL held
        // back again: the skull medallion drifted up); v24 packs hold
        // Super-xBR output under those names.
        // v26: wave 9 closes (2026-08-26) — SLADSKUL lands on the third
        // pass (skull medallion position-pinned); v25 packs hold
        // Super-xBR output under that name.
        // v27: wall mips wrap vertically (2026-08-26) — WrapFor walls went
        // RepeatX -> RepeatXY alongside the Repeat-V wrap fix for tall
        // walls, so v26 packs hold mips with stale clamped edge rows.
        // v28: wave 10 (2026-08-26) — 26 flat redraws (the static floor/
        // ceiling core: hex slabs, concrete, panels/planks, stone/organic,
        // TLITE6_5); v27 packs hold Super-xBR output under those names.
        // v29: masked redraw alpha (2026-08-26) — AQMETL21/AQMETL15 redraws
        // regain the native hole mask (wave 8 shipped them opaque, which
        // filled two-sided grate holes solid), and masked redraws now get
        // AlphaBleedGuard before sharpen/mips; v28 packs hold opaque albedo
        // under those names.
        // v30: wave 11 (2026-08-26) — 11 masked mid-texture redraws with
        // real alpha (grates/bars/lattice/wire, window, vines, BRNSMAL
        // stubs); v29 packs hold Super-xBR output under those names.
        // v31: wave 12 (2026-08-27) — 36 switch redraws (18 SW1/SW2 pairs,
        // one composition per pair); v30 packs hold Super-xBR output
        // under those names.
        // v32: wave 13 (2026-08-27) — 27 flat-tail redraws (organic, panels,
        // AQF tech, lamp plates) incl. the STEP1_F/STEP2_F flat-namespace
        // aliases; v31 packs hold Super-xBR output under those names and
        // the pre-fix STEP floors held the wall composite.
        // v33: HUD wave 1 set A (2026-08-28) — STBAR/STARMS display redraws
        // enter the HUD job as the finished 4x level; v32 packs hold
        // Super-xBR output under those names.
        // v34: HUD wave 1 set B (2026-08-28) — the 12 tall red counter
        // digits; v33 packs hold Super-xBR output under those names.
        // v35: HUD wave 1 set C (2026-08-28) — the 20 small digits as
        // deterministic nearest-4x (crisp Classic look in the redraw slot);
        // v34 packs hold Super-xBR output under those names.
        // v36: HUD wave 1 set D (2026-08-28) — the 9 key icons; v35 packs
        // hold Super-xBR output under those names.
        // v37: HUD wave 2 set 1 (2026-08-28) — the marine face, healthy
        // band + god mode (9 lumps); v36 packs hold Super-xBR output
        // under those names.
        // v38: HUD wave 2 set 2 (2026-08-28) — face pain bands 1-2
        // (16 lumps); v37 packs hold Super-xBR output under those names.
        // v39: HUD wave 2 set 3 (2026-08-28) — face pain bands 3-4 + the
        // death face (17 lumps, wave complete); v38 packs hold Super-xBR
        // output under those names.
        // v40: world wave 14 (2026-08-29) — the AQ wall tail, 23 lumps
        // (panels/pipes/rust/tiles + 9 masked); v39 packs hold Super-xBR
        // output under those names.
        // v41: wave 14 close (2026-08-29) — the remaining 28 AQ lumps
        // (metal/support anti-copy re-rolls, concrete/trim, PANL09+SECT07
        // composition re-rolls, the AQLITE flicker five); v40 packs hold
        // Super-xBR output under those names.
        // v42: wave 15 (2026-08-30) — the animated walls, 20 lumps (falls
        // SFALL/WFALL/BFALL with frames 2-4 synthesized by scrolling the
        // frame-1 anchor, ROCKRED/SLADRIP anchor-pinned in-place frames,
        // the FIREBLU chaos pair); v41 packs hold Super-xBR output under
        // those names. WFALL also joins the fluid class this version.
        // v43: SW1COMP/SW2COMP composition re-roll (2026-09-01) — the wave-12
        // switch plate drew ~10 texels low and narrow, cropping the keypad in
        // the 32-unit E1M2 niche (line 1854); v42 packs hold the drifted
        // plate under those names.
        // v44: wave 16 (2026-09-01) — the AQF flat tail, 39 lumps (rust metal,
        // grey plates incl. the AQF051 lift floor, dark grates, light panels
        // with flicker grids pinned, specials; AQF003/AQF055 composition
        // re-rolls); v43 packs hold Super-xBR output under those names.
        // v46: HUD wave 3 (2026-12-31) — panel, ARMS, keys and digits redrawn
        // smooth at 8x, face rims cleaned; never shipped.
        // v47: the same drawings as 3x pixel art.
        // v48: the CONS1_1/5/7/9 computer console flats (2026-12-31); v47
        // packs hold Super-xBR output under those names.
        // v49: the liquid flats, 18 frames (2026-12-31); v48 packs hold
        // Super-xBR output under those names.
        // v50: wave 18, 22 rarer flats and grates (2027-01-01).
        public const int Value = 50;
    }
}
