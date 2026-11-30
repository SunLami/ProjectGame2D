# Sandbox RPG Development Plan

Skill Points/learning/loadout V13 integration: [Skill Progression](SkillProgression.md).

SkillPanel assets: [Skill Icon Asset Pack](SkillIconAssetPack.md) — 12 icons, English tooltip copy and learning costs (D-116); runtime status in SkillProgression.md.

SkillPanel frame/components: [UI Asset Pack](SkillPanelUIAssetPack.md) — separate generated components; assembled in the presentation prefab below.

SkillPanel presentation: [Implementation Report](SkillPanelImplementationReport.md) — prefab and DemoScene overlay; current learning/progression backend in SkillProgression.md.

SkillHUD (bottom-right, Q/E/R/T + Shield), per-skill cooldown, and Shield block/VFX: see D-118 in [Decision Register](DecisionRegister.md).

Đây là bộ tài liệu nguồn chuẩn để phát triển luồng nền tảng của project. Khi một quyết định thay đổi,
cập nhật tài liệu liên quan trước hoặc cùng lúc với code.

## Tầm nhìn đã thống nhất

- Game offline sandbox RPG, không chơi theo màn.
- `DemoScene` là integration playground để dựng và test mọi chức năng, không phải scene production.
- `MainMenu` là scene riêng; các world scene production về sau nhận feature bằng prefab/installer.
- Pause/Inventory/Settings trong DemoScene/world scene chỉ là gameplay UI overlay.
- Có đúng ba save slot ở phiên bản đầu.
- New Game tạo nhân vật mới và spawn tại Tutorial Area.
- Continue tải slot cũ và spawn tại area/vị trí đã lưu.
- Tutorial không bắt buộc để khám phá sandbox, nhưng chuỗi Tutorial Quest là điều kiện mở Main Quest.
- Daily Quest nằm ngoài phạm vi nền tảng đầu tiên.

## Thứ tự đọc

1. [Roadmap](Roadmap.md): phase, dependency, deliverable và điều kiện hoàn thành.
2. [Runtime Architecture](RuntimeArchitecture.md): scene flow, manager boundary và lifecycle.
3. [DemoScene Workflow](DemoSceneWorkflow.md): chuẩn dựng, đóng gói và kéo feature sang scene khác.
4. [Data-Driven Development](DataDrivenDevelopment.md): definition/runtime/save, ID, catalog, handler và validation.
5. [Save and World Persistence](SaveAndWorldPersistence.md): ba slot, schema, atomic write và restore order.
6. [Tutorial and Quest Progression](TutorialAndQuestProgression.md): tutorial tự do, quest gate và dữ liệu lưu.
7. [UI and Interaction Flows](UIAndInteractionFlows.md): Main Menu Scene so với gameplay overlays.
8. [Quality Strategy](QualityStrategy.md): test matrix, failure cases và Definition of Done.
9. [Decision Register](DecisionRegister.md): các lựa chọn đã chốt, đề xuất và còn mở.
10. [GameStateManager Architecture](../GameStateManager.md): implementation state coordination hiện tại và migration đích.
11. [Phase 0 Baseline Report](Phase0BaselineReport.md): snapshot kiểm tra DemoScene, Build Settings và các việc còn lại.
12. [Phase 1 Implementation Report](Phase1ImplementationReport.md): trạng thái triển khai bootstrap, state, session và scene flow.
12a. [Phase 2 Implementation Report](Phase2ImplementationReport.md): trạng thái triển khai save slot repository/file foundation.
12b. [Phase 3 Implementation Report](Phase3ImplementationReport.md): trạng thái New Game/Continue, SpawnRegistry và Player restore.
12c. [Phase 4 Implementation Report](Phase4ImplementationReport.md): trạng thái Inventory/Equipment/Stat persistence.
12d. [Phase 5 Implementation Report](Phase5ImplementationReport.md): trạng thái Input tutorial (TutorialManager, domain event, save/restore, AreaTriggerZone).
12e. [Phase 6 Implementation Report](Phase6ImplementationReport.md): Quest backend (definitions, runtime, save, objective events, NPC service).
12f. [Phase 7 Implementation Report](Phase7ImplementationReport.md): Shop/Crafting backend (ShopService, CraftingService, quest integration).
12g. [Phase 8 Implementation Report](Phase8ImplementationReport.md): World persistence backend (WorldObjectRegistry, persistent chest/pickup/boss/resource node, save/restore, MapManager rebind).
12h. [Phase 9 Implementation Report](Phase9ImplementationReport.md): Save/Load/Return/Quit backend (GameplaySessionController, dirty-session tracking, SceneFlowService slot-leak fix).
12i. [Phase 10 Implementation Report](Phase10ImplementationReport.md): Hardening và content-ready audit (save migration pipeline, soak test, profiling, recovery contract, build verification, authoring docs).
12j. [Content Authoring Guide](ContentAuthoringGuide.md): hướng dẫn thao tác cụ thể thêm item/quest/shop/recipe/world entity/area-spawn mà không sửa manager core.
13. [Typography Standard](Typography.md): Digital Disco là font family chuẩn, TMP default và attribution bắt buộc.
12. [Service Ownership and Lifecycle](ServiceOwnershipLifecycle.md): inventory singleton, scene reference và lifecycle đích.
13. [Input System Inventory](InputSystemInventory.md): action maps, scene bindings và migration gate cho MainMenu.
14. [Data Asset and Stable ID Inventory](DataAssetStableIdInventory.md): toàn bộ custom ScriptableObject/catalog và chất lượng ID hiện tại.
15. [Content Validation](ContentValidation.md): cách chạy validator, rule và severity hiện có.
16. [Forest RuleTile Authoring](ForestRuleTileAuthoring.md): cách sinh, kiểm tra và cập nhật RuleTile học từ `Forest.tmx`.
17. [Intro Cutscene](IntroCutscene.md): nội dung, Timeline, UI thoại và quy tắc khởi chạy intro Orynthals.
18. [MapNhat UI State Machine Integration Plan](MapNhatUiStateMachinePlan.md): kế hoạch kéo gameplay UI
    từ DemoScene sang MapNhat dùng chung GameStateManager; cần chốt D-019 trước khi triển khai.
19. [Gameplay Timeline](GameplayTimeline.md): chuỗi Timeline gameplay sau Intro, hiện author Scene 01 qua cầu.
20. [Fishing System](FishingSystem.md): data cá, unique fish instance, minigame, Inventory/save và quy trình authoring.
21. [Farming System](FarmingSystem.md): quick bar contract, fixed plots, crop growth/harvest và save.
22. [Farming Content Authoring Guide](FarmingContentAuthoringGuide.md): quy trình tạo harvest item,
    crop definition, seed item, catalog entry, nguồn cấp seed và checklist test.
22. [Dark Light Fantasy UI Style Guide](DarkLightFantasyUIStyleGuide.md): visual language chuẩn lấy
    Inventory v5 làm reference khi migration từng gameplay UI.
23. [Audio SFX System](AudioSfxSystem.md): catalog SFX one-shot cho MainMenu/IntroCutscene/MapNhat,
    kiến trúc `SoundFXManager.PlaySfx`/`SoundFXLibrary`, convention ID/file và handoff gen audio cho Codex.
24. [Resource Content](ResourceContent.md): ID, node drop, recipe, NPC market và khoảng giá chuẩn cho resource sheet.
25. [Equipment Content](EquipmentContent.md): tên, level gate, stat, giá, recipe và NPC chuẩn cho Equipment sheet.
26. [Pixellab Character Asset Pipeline](PixellabCharacterAssetPipeline.md): cấu trúc asset Player gốc
    (Parts/canvas/SpriteLibrary) và bài học kỹ thuật từ nhánh gen animation nhân vật (Fishing/Farming)
    bằng Pixellab — nhánh này đã dừng, xem SkillVfxPipeline.md §5 cho lý do; giữ lại làm tham khảo kỹ
    thuật (pivot/PPU thật, kỹ thuật tách layer) nếu quay lại sau.
27. [Skill VFX Pipeline](SkillVfxPipeline.md): kế hoạch đang làm — skill projectile/định hướng dùng
    lại animation tấn công có sẵn, layer `SkillFX` mới + ẩn/hiện Weapon lúc cast, quy trình gen VFX
    bằng Pixellab (đơn giản hơn animation nhân vật vì không cần tách layer). Khung 6 skill-shape dùng
    chung mọi nguyên tố; phạm vi production hiện tại thu hẹp còn 3 nguyên tố khớp Boss (Thủy/Địa/Phong,
    D-070) thay vì 7 nguyên tố — bộ Hỏa giữ làm tham khảo template.
28. [Thuy Skill VFX Art Style Guide](ThuySkillVfxArtStyleGuide.md): công thức prompt chuẩn bắt buộc
    (D-072) cho mọi VFX Thủy — hard-edged chunky cel-shade, nước phải "turbulent" (mép răng cưa + bọt
    trắng, lốc xoáy phải có lỗ tối ở tâm), quy tắc animation chống giật/seam (reverse-frame thay vì lặp
    frame hoặc ghép nhiều object), cộng các lưu ý kỹ thuật Sorting Layer/Y-sort và giới hạn base64 của
    Pixellab MCP. Đọc trước khi gen VFX cho bất kỳ skill Thủy/Địa/Phong nào tiếp theo.
29. [Geo Skill VFX Art Style Guide](GeoSkillVfxArtStyleGuide.md): style guide bộ Địa/Nham (D-075),
    kế thừa D-072, bảng màu nâu đất/be, đá góc cạnh; Skill 1 Thạch Trụ đã có asset.
30. [Wind Skill VFX Art Style Guide](WindSkillVfxArtStyleGuide.md): style guide bộ Phong (D-080), kế thừa D-072/D-075, bảng màu
    trắng/mint/xanh ngọc, gió vẽ bằng vệt cong + lá + lông; mọi hiệu ứng là animation Pixellab.
31. [Combat & Skill SFX Plan](CombatSkillSfxPlan.md): kế hoạch SFX combat Player + 3 bộ skill (D-082), DemoScene-first,
    kèm ứng viên Freesound CC0 và hạ tầng audio đề xuất; chờ user duyệt.
32. [Boss Arena Map Design](BossArenaMapDesign.md): thiết kế map boss Thủy/Địa/Phong (D-083), khung layout chung,
    cấu trúc scene, điểm nối trụ teleport/trụ triệu hồi, kế hoạch asset (đã chốt các điểm mở).
33. [Boss Arena Art Style Guide](BossArenaArtStyleGuide.md): art arena "skill-grade" — Pixen chi tiết PPU 48 (thay tileset 16px),
    công thức prompt, bảng màu theo hệ, mẫu pilot Earth.
34. [Boss Encounter Concepts](BossEncounterConcepts.md): ý tưởng 3 boss Địa/Thủy/Phong — môi trường, bộ 5 skill, đợt combo,
    cơ chế map riêng, animation/ngân sách (D-084); chờ user duyệt.
35. [Earth Boss Combat Plan](EarthBossCombatPlan.md): combat boss Earth có Dash (D-086) — 5 skill, 3 phase, đợt Combo→Recovery,
    kiến trúc `BossController/BossDefinition`, kết quả kiểm chứng Play Mode.
36. [Boss Animation Plan](BossAnimationPlan.md): animation boss Earth phương án A (D-092) — 8 clip animate_image 256×256, phát theo skill,
    ánh xạ pose↔skill, tiêu chí M4.
37. [Water Boss Combat Plan](WaterBossCombatPlan.md): đề xuất combat boss Thủy (cua D) — cơ chế triều, 5 skill, đợt, art/kiến trúc cần thêm;
    chờ user duyệt (D-101 sau khi duyệt).
38. [SFX Pipeline & Full-Game SFX](SfxPipeline.md): pipeline Tools/sfx (Pixabay → WAV/OGG, QA, CREDITS — D-122 thay Freesound/synth), hạ tầng runtime, điểm gọi và kiểm chứng SFX toàn game (D-103, D-122).
39. [Enemy Pathfinding Plan](EnemyPathfindingPlan.md): A* grid tự viết cho enemy thường + wildlife (D-109) — đã implement 2026-11-26, prefab `PathGrid` trong MapDuy; chờ owner test Play Mode.
40. [Wind Boss Combat Plan](WindBossCombatPlan.md): boss Cú Thần Thiên Phong (D-111) — 6 skill, 3 phase, map Thiên Đài `BossArena_Wind` (D-110), art cắt lớp + clip cast; chờ user duyệt trước khi code skill.
41. [Boss Combat Audit](BossCombatAudit.md): kiểm tra combat Earth/Water/Wind (số đo Play Mode, lỗi, so với game chuyên nghiệp, đề xuất code + asset); §9 = test toàn trận bằng `BossFightBot` và cân bằng theo cấp **Earth Lv10 → Wind Lv20 → Water Lv30** (D-121).
42. [Inventory Tabbed Redesign Plan](InventoryTabbedRedesignPlan.md): kế hoạch độ lại toàn bộ
    `InventoryUIController` với bookmark All/Weapon/Resources/Food/Potion và Quick Assign 1–4; giữ
    contract quick bar tám slot hiện có, chờ owner duyệt mapping category trước khi gen/implement.
43. [Analytics Tracking](AnalyticsTracking.md): D-125 — Firebase/GA4 Measurement Protocol cho PC/macOS,
    tracking plan v2 cho UA (event, context, cohort, attribution PC), consent và hàng đợi offline.

Kế hoạch chuẩn hóa Canvas, kích thước và layout theo từng cửa sổ: [Popup Layout Standard](PopupLayoutStandardPlan.md).

## Quy tắc quản trị tài liệu

- [PlayerHUD consolidation](PlayerHUDRedesign.md): D-115, owner-approved bottom-left four-slot HUD,
  fill-only HP/STA/MP, EXP text and V11→V12 quick-bar migration (2026-10-09).

- Đây là source of truth bắt buộc trước mọi thay đổi code, prefab, scene, data asset hoặc save contract.
- Trước khi triển khai, phải đọc tài liệu subsystem liên quan và đối chiếu yêu cầu mới với Decision Register.
- Nếu yêu cầu mới xung đột kiến trúc, bỏ qua dependency hoặc gây rủi ro dữ liệu/progression, phải phản biện trước khi làm.
- Không âm thầm thay đổi quyết định đã Accepted; cập nhật tài liệu và Decision Register sau khi thống nhất.
- Code, test, Unity asset, trạng thái roadmap và tài liệu phải được cập nhật đồng bộ trong cùng thay đổi khi liên quan.
- Mỗi phase chỉ bắt đầu khi dependency của nó đã đạt acceptance criteria.
- Không dùng tên asset, quest hoặc area làm ID lưu nếu ID có thể bị đổi bởi designer.
- Không thêm dữ liệu vào save mà không cập nhật `saveVersion` và migration plan.
- Không cho UI trực tiếp sở hữu save/load, world restore hoặc `Time.timeScale`.
- Một phase được đánh dấu hoàn tất chỉ sau khi có test và play-mode verification, không chỉ vì compile được.

## Trạng thái hiện tại

- `GameStateManager` nền tảng đã tồn tại và điều phối Pause/Inventory/Settings trong gameplay.
- `DemoScene` đang là nơi integration chính thức; không được đổi thành GameScene trong roadmap.
- Phase 1 foundation đã migration sang `GameState.GameplayMenu`/`GameplayMenuPage`, bootstrap explicit
  MainMenu/DemoScene và khóa gameplay input theo state.
- Return Main Menu từ Pause Menu đã load qua SceneFlowService, clear session và teardown gameplay roots
  được đăng ký trong DemoScene `_SceneContext`.
- Save đã là hệ thống save slot hoàn chỉnh: 3 slot, atomic write/backup, migration V1→Current, Save
  Game slot picker (Empty/Overwrite/Save As/Delete) trong Pause Menu. Chi tiết:
  [SaveAndWorldPersistence.md](SaveAndWorldPersistence.md).
- Build Settings hiện dùng `Bootstrap` index 0, `StudioIntro` index 1, sau đó `MainMenu`,
  `IntroCutscene` và `MapNhat`. `StudioIntro` bắt buộc phát đủ tối thiểu 8 giây của
  `LogoSaigonMelon.mp4` kèm audio, không cho skip, rồi tự chuyển vào `MainMenu`; Return Main Menu
  không phát lại splash (D-061).
  Từ 2026-09-07,
  `MainMenuController._gameplaySceneName = "MapNhat"` — New Game/Continue vào thẳng `MapNhat` sau
  Loading (D-019 Accepted). `DemoScene` đã bị **gỡ khỏi Build Settings** (theo yêu cầu người dùng
  2026-09-07) nhưng file scene vẫn còn nguyên và vẫn là integration playground (D-001 không đổi) —
  chỉ mở trực tiếp trong Editor để dựng/test tính năng, không còn nằm trong luồng Player build. Feature
  test xong ở DemoScene sẽ được promote sang MapNhat theo đúng quy trình ở
  [DemoSceneWorkflow.md](DemoSceneWorkflow.md). Chi tiết: [MapNhatUiStateMachinePlan.md](MapNhatUiStateMachinePlan.md).
- **Phase 10 (phase cuối của roadmap nền tảng này) đã `CONTENT_READY` — 2026-08-23.** Toàn bộ nền
  tảng (state machine, scene flow, save/load, inventory/equipment, tutorial, quest, shop/crafting,
  world persistence, hardening) đã qua automated test + physical Player build acceptance. Bước tiếp
  theo là sản xuất content thật theo [ContentAuthoringGuide.md](ContentAuthoringGuide.md); xem
  [Phase10ImplementationReport.md](Phase10ImplementationReport.md) và
  [Roadmap.md](Roadmap.md) cho chi tiết đầy đủ.

## Ngoài phạm vi nền tảng này

- Daily Quest generation/reset.
- Cloud save và đồng bộ nhiều thiết bị.
- Multiplayer.
- World streaming/additive scene production.
- Mod support.
- Procedural quest generation.

Các mục trên có thể thêm sau, nhưng kiến trúc ID/version/event trong bộ tài liệu này phải không chặn chúng.

Skill icon V2 (12 elemental skills + shader-matched Shield, owner requested 2026-10-16):
[Generation and integration report](SkillIconV2.md).

Current shared SkillHUD/SkillPanel icon layout (2026-10-17):
[Shared icon presentation](SkillIconSharedPresentation.md).

2026-10-22 owner-approved Quest Offer art refresh: three built-in ImageGen pixel sprites, shared prefab/builder synchronized and isolated Editor render reviewed. Details/prompts/remaining gameplay acceptance: [Quest Offer visual refresh](QuestOfferVisualRefresh.md).

2026-10-22 owner-requested twelve-skill MapNhat VFX audit: ground/water terrain renderers promoted
to Ground1 (all terrain and water) below Default. Ground VFX retain documented negative orders below actors;
MapNhat terrain must not use Default above these effects. Earth 4 rune rendering verified with an
isolated Editor sample. Details, affected skills, changed map layers and manual acceptance limits:
[MapNhat skill sorting audit](SkillMapNhatSortingAudit.md).

2026-10-22 owner request: remove Minimap from Bootstrap shared HUD; QuestTracker moves top-right with no background, separate category/objective icons and generated pixel-art header separator. FullMap (M) retained. Implementation/prompt/acceptance: [QuestTracker refresh](QuestTrackerTopRightRefresh.md).

Items List expansion (D-119, 2026-10-22): [content contract and verification](SheetContentExpansion.md). Adds percentage potions, refresh-only timed buffs, crops, wildlife and material recipes; definitions use V13 resolver contracts. Production world placement remains gated by the recorded baseline validation issues.

2026-11-04 branch integration: [merge choices and verification](BranchMergeVerification.md).

2026-11-25 D-120: 13 out-of-sheet ItemSO retired and replaced by sheet items; save V14 migrates old IDs. Mapping, impact and verification: [Decision Register](DecisionRegister.md) D-120, [Save](SaveAndWorldPersistence.md).

2026-11-25 Act I "A Stop in Heorte" completion pass: [Tutorial and Quest Progression](TutorialAndQuestProgression.md) "Act I guidance and completion pass".

2026-11-25 item icon refresh — 123 dedicated inventory sprites, with visually equipped gear
derived from its idle sprites. See [equipment icon sources](EquipmentContent.md#inventory-icon-refresh--2026-11-25)
and [item icon coverage](SheetContentExpansion.md#inventory-icon-refresh--2026-11-25).
