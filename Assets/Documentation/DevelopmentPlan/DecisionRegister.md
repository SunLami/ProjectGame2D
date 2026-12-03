# Architecture and Game-Design Decision Register

## D-118 — SkillHUD, per-skill cooldown, and Shield block (Accepted, owner request 2026-10-14)

Supersedes D-116's "No mana/cooldown or save-schema changes" for cooldown only (mana/save still
untouched). Adds:
- **SkillHUD**: bottom-right HUD mirroring PlayerHUD's bottom-left, built into
  `Assets/Prefabs/UI/GameplayUIRoot.prefab` (sibling of `PlayerHUD`) via
  `Assets/Editor/SkillHUDBuilder.cs`. Four Q/E/R/T diamond slots show the equipped skill's icon
  (`PlayerStat.Skills.Equipped(slot)` + `SkillCatalog`) and a radial cooldown overlay; a fifth,
  larger diamond shows a fixed Shield icon, highlighted while `Player.IsBlocking`. Empty/unlearned
  slots stay dimmed and do not cast (unchanged from D-116). Key labels/cooldown overlay are runtime
  UI layers, never baked into `skill_hud_frame_v1.png`.
- **Per-skill cooldown**: `SkillCatalog.Definition.cooldownSeconds` (default 1s, data-driven, no
  code change needed to retune per skill). Enforced once, in `SkillTestHarness.TryCastLoadoutSlot`
  (the same bridge that already gates learned/equipped/catalog-resolved casting) — `GetCooldownFraction01(slot)`
  exposes the remaining fraction for SkillHUD to read, so UI and the actual cast gate can never
  disagree. Cooldown is keyed by loadout slot index, not skill id, so swapping the equipped skill
  doesn't inherit a stale cooldown. No save-schema change (cooldown state is session-only, like
  dash/attack cooldowns elsewhere).
- **Shield (hold RMB)**: always available from game start, independent of SkillCatalog/Skill Points
  (not a learnable skill). `PlayerShieldBlock.cs` (partial `Player`): holding RMB (gated off while
  aiming/ground-targeting a skill, dead, or attacking) applies `PlayerStat.IsBlocking = true`, which
  `ReceiveDamage` reduces by a flat `_blockDamageReduction` (default 70%) on top of
  Defense/DamageReduction; continuously drains stamina (`_shieldStaminaDrainPerSecond`, default
  20/s) and auto-releases at 0 stamina, on release, or on death.
- **Shield VFX**: `Assets/Shaders/ShieldBubbleFX.shader` — a hand-written URP shader (not Shader
  Graph, not a Pixellab sprite animation; see rationale below), procedural fresnel-rim glass bubble.
  Two quads on Player (`ShieldFXBack`, `ShieldFXFront`, both using the same shader with `_HalfSide`
  0/1) split the ring so the far half renders behind the character (`sortingOrder -1`, below
  Body/Head) and the near half renders in front (`sortingOrder 2`), with a fully transparent centre
  either way. **Critical URP gotcha**: this project's URP uses the 2D Renderer (`Renderer2DData`),
  which only renders passes tagged `"LightMode" = "Universal2D"` — a pass with no LightMode tag
  compiles clean but renders nothing, silently. Toggled by `PlayerShieldBlock` alongside the gameplay
  flag.

### Why a hand-written shader instead of Shader Graph or Pixellab

Owner asked for a Shader Graph bubble shield (referencing a "Unity Shader Graph VFX - Bubble Shield"
tutorial). Several Pixellab `vfx_workbench` attempts (ring/arc layers, radial "volume" glow splits)
could not reach a convincing glass-bubble look at this canvas/colour-count — see
`Assets/Documentation/DevelopmentPlan/Handoffs/CodexToClaude.md` (`SKILLHUD_SHIELD_ASSETS_ART_READY`)
for the earlier static-reference attempt, also rejected for the same "flat ring, not a bubble"
reason. A hand-written `.shader` was used instead of authoring an actual `.shadergraph` asset because
Shader Graph's serialized node-graph format is not reliably hand-authorable/scriptable; the HLSL
file implements the identical fresnel-rim technique (a faked hemisphere normal from UV
distance-from-centre, then a real Fresnel term against a fixed top-down view direction) and is fully
text-reviewable/version-controlled like the rest of the codebase.

## D-117 — Inventory categories and quick-bar eligibility (Accepted, 2026-10-14)

Owner replaces bookmarks with All, Equipment (all equipment), Resources (materials), Consumption
(Potion/Food/Drink), Others (Orb/Seed/Fishing Bait). ItemSO.usedItems gates quick-bar assignment and
resolution. quickBarUseMode: Inactive selects for farming/fishing; Active sends ActiveItemUseRequested
on gameplay keys 1–4 with positive stock. Teammate owns effects and atomic consumption; no handler
means no effect or quantity change. UI clicks/drag only select. Old ineligible quick-bar IDs remain
in save snapshots for recovery but resolve hidden/unusable. No Inventory loss or save-schema change.
Owner handles manual testing; no automated tests or Play Mode changes for this slice.

## D-116 — SkillPanel art and learning costs (Accepted, owner request 2026-10-10)

2026-10-14 owner requests centered SkillPanel and no footer help text. Board and Content now use
center anchors at (0,0), retaining size; existing Help is inactive and builder no longer creates it.
Hover tooltip continues to clamp to Canvas edges independently. Manual visual verification is owner-led.

2026-10-14 owner requests hover tooltip beside cursor, replacing click-to-open. Hover library or equipped
skill icon opens its description to cursor's right, clamped to Canvas edges. Popup follows while over
the icon and freezes while entering it to click Learn; owner reverted the fixed-on-entry revision.
A 0.2s unscaled exit grace bridges the pointer gap. Leaving both icon/popup hides it;
drag, closing or disabling the panel hides it immediately. No learning/save/casting changes. Owner tests.

2026-10-14 owner authorizes DemoScene loadout casting: slots 0–3 map to Q/E/R/T, key labels
remain visible when equipped. Remove Tab element-kit switching and the direct debug Test Skill button.
Catalog definition supplies SkillCastKind; bridge dispatches behavior handlers, not hardcoded skill IDs.
Only learned, equipped, catalog-resolved skills cast while gameplay input is allowed. Empty slots do
nothing. Existing aiming/click confirmation and per-skill prefab parameters remain unchanged.
No mana/cooldown or save-schema changes. Owner performs manual testing; do not run tests/Play Mode.

2026-10-13 owner authorizes Skill Points/learning/drag-loadout implementation. PlayerStat owns pure
SkillProgressionState; immutable SkillCatalog resolves explicit stable IDs. Save V13 adds player.skills
(points, awardedThroughLevel, learned IDs, four loadout IDs). V12 migration backfills level-1 points
once, with no learned skills; New Game has zero. Restore never fires/grants level rewards. Missing
definition IDs are retained in saves and shown unavailable, never silently removed/refunded. Assignment
requires a learned catalog skill, moves duplicate assignment and replaces target (does not unlearn).
Drag outside cancels; ghost is non-raycast UI and cleaned on close/disable. Skill casting/mana/cooldown
integration is separate; this is not Inventory quickbar. Learning and loadout changes dirty the session.

UI assembly authorized by owner: create independent SkillPanel prefab and DemoScene instance,
append GameplayMenuPage.Skills (preserve existing ordinals). P is a serialized application UI action
owned/enabled by SkillPanelUI, gated to Playing / its own page; existing coordinator owns Escape.
This presentation slice includes selectable descriptions and disabled Learn / empty loadout;
no simulated spending, progression, casting or save data. Numeric SP is unknown (`--`) until a real
read model is bound. Entry IDs are presentation metadata only, not accepted persistent skill IDs.

Owner approved the SkillPanel mockup; generate accurate icons first, matching Inventory/PlayerHUD.
Water/Earth/Wind each have four skills, with learning Skill Point costs 2/3/4/5 respectively.
All UI and tooltip text is English. Transparent motifs are separate from frames, badges and dynamic state.
This approves visual/content direction, not runtime learning/save implementation. +1 SP per gained level
and four learned-skill loadout slots require data/save contracts before integration; these are independent
of Inventory quick slots. Existing gameplay VFX are unchanged. See SkillIconAssetPack.md for mapping,
English copy, exact prompts and remaining gates.

## D-115 — PlayerHUD consolidation (Accepted, owner request 2026-10-09)

Supersedes the HUD placement/presentation and eight-slot parts of D-028/D-029/D-057/D-114.
Use the owner-approved no-vitals-text mockup: bottom-left at 1920x1080, four diamond quick slots
(1 top, 2 left, 3 right, 4 bottom), walnut/antique-gold/sapphire matching Inventory. EXP amber with
current/required text, level TMP; stamina green, mana blue, health red are fill-only. All dynamic
content is separate from generated frame. Remove BottomHUD, not UnifiedGameplayHUD's Map/Character/
Minimap services. Quick bar runtime/save is four slots; V11→V12 keeps assignments 1–4, drops only
assignments 5–8 (never Inventory items), invalid selected index falls back to 0. Migration is in-memory.
Mana is a real PlayerStat runtime resource for future skill casts, serialized max default 100;
no new mana save field, automatic regeneration, skill costs or skill cooldown behavior in this UI slice.
Future cooldowns are per skill identity, not per quick slot, and require a separate gameplay integration.
See PlayerHUDRedesign.md for assets, binding and verification gates.

D-115 size revision (owner request 2026-10-09): reduce the overly dominant 816x272px HUD
uniformly to approximately 588x196px at 1920x1080 (presentation scale 0.72); retain 32px
bottom/left inset, source aspect, four-slot mapping and Inventory art. No gameplay/save change.

D-115 polish revision (owner request 2026-10-09): place EXP immediately before the current/required
ratio in one dynamic text; use amber positive fill and dark empty track, with masked fills covering
the complete frame openings (including slanted ends). No fabricated progress at zero EXP.

D-114 visual revision (Accepted, owner request 2026-10-07): dùng nguyên ảnh khung inventory
owner cung cấp (`inventory_complete_frame_approved.png`), không ghép các khung trang trí gen riêng.
Giữ tỷ lệ ảnh gốc; text, icon, Close X và hit/drag targets vẫn độc lập; QA tại 1920x1080.

File này ghi các quyết định ảnh hưởng kiến trúc. `Proposed` là mặc định khuyến nghị để team có thể
tiếp tục thiết kế; phải đổi thành `Accepted` trước phase implementation liên quan.

| ID | Quyết định | Trạng thái | Mặc định đề xuất | Cần chốt trước |
|---|---|---|---|---|
| D-001 | Vai trò DemoScene | Accepted từ yêu cầu | Integration playground; feature được đóng prefab/installer rồi kéo sang scene thật | Phase 0 |
| D-002 | Số save slot | Accepted từ yêu cầu | Chính xác 3 slot | Phase 2 |
| D-003 | Continue behavior | Proposed | Mở danh sách save hợp lệ; thêm Continue Last sau | Phase 3 |
| D-004 | New Game overwrite | Proposed | Slot có dữ liệu cần confirm rõ; không overwrite một click | Phase 2 |
| D-005 | Save khi combat | Proposed | Chỉ manual save ngoài combat/danger; UI giải thích lý do | Phase 9 |
| D-006 | Inventory pause world | Proposed | Pause world ở bản offline đầu | Phase 1 |
| D-007 | Dialogue pause world | Proposed | World chạy nhưng player input khóa; đánh giá nguy cơ bị tấn công | Phase 5/6 |
| D-008 | Tutorial skip | Proposed | Cho skip có confirm; vẫn cần Tutorial Quest để mở Main Quest | Phase 5 |
| D-009 | Tutorial Quest bắt buộc | Accepted từ yêu cầu | Không bắt buộc sandbox; bắt buộc để nhận Main Quest | Phase 6 |
| D-010 | Player death | Accepted | Popup Return to Village có bộ đếm 30 giây theo thời gian thực. Người chơi có thể về làng MapNhat miễn phí ngay hoặc chờ hết giờ. Khi về làng, nhân vật được hồi đầy tài nguyên và giữ tiến độ phiên chơi. | Player / World travel |
| D-011 | Initial save timing | Proposed | Ghi save sau New Game restore thành công | Phase 3 |
| D-012 | Autosave | Proposed | Chưa có ở foundation; manual save trước | Phase 9/10 |
| D-013 | Character creation scope | Open | Tối thiểu character name; appearance nếu hệ thống sẵn sàng | Phase 3 |
| D-014 | Obtain objective semantics | **Accepted — 2026-08-22** | `ObtainObjectiveMode` field trên từng `QuestObjectiveDefinition`: `CountAcquired` (counter cộng dồn, không giảm khi dùng) hoặc `RequirePossession` (kiểm tra sở hữu hiện tại >= targetCount, không phải counter). Không có rule ngầm định toàn cục. | Phase 6 |
| D-015 | Resource respawn clock | **Accepted — 2026-08-23** | `nextRespawnUtcTicks` lưu `DateTime.UtcNow.Ticks` tuyệt đối tại thời điểm harvest + respawn duration; `IsAvailable` so sánh trực tiếp với `DateTime.UtcNow.Ticks` hiện tại, không polling. Elapsed thời gian thật (kể cả lúc app đóng) tự nhiên được tính vì dùng UTC tuyệt đối, không phải in-game playtime tích lũy; chưa có catch-up/rate-limit/batch simulation đặc biệt cho khoảng offline dài. | Phase 8 |
| D-016 | Save format | Proposed | JSON versioned + backup; cân nhắc compression/encryption sau | Phase 2 |
| D-017 | Return Main Menu dirty state | **Accepted — 2026-08-23** | Cập nhật theo yêu cầu chủ dự án: Back to Menu luôn hỏi Save and Return / Return Without Saving / Cancel khi đang chơi trong một ô lưu, kể cả phiên đang sạch. Save and Return chỉ thoát sau khi ghi thành công. Phiên Development không có ô lưu nên về menu trực tiếp. Quit Desktop vẫn hỏi khi có thay đổi chưa lưu. **Revision 2026-11-29 (owner request):** Back to Menu và Exit (Quit Desktop) trong PauseMenu đều luôn hỏi khi đang chơi trong một ô lưu (kể cả phiên sạch); Save and Return / Save and Quit mở Save Slot picker để người chơi chọn slot (Empty ghi ngay, slot có dữ liệu cần Confirm Overwrite), chỉ về menu/thoát sau khi ghi slot đã chọn thành công; Back/Cancel ở picker hoặc save lỗi ở lại Pause. Phiên Development thoát trực tiếp. API: `BeginSaveToSlotBeforeReturn/Quit`, `CancelPendingExitAfterSave`. | Phase 9 |
| D-024 | Dirty-session event contract | **Accepted — 2026-08-23** | `SessionDirtyTracker` (scene service) đánh dấu dirty qua: `InventoryManager.OnInventoryChanged`, `EquipmentManager.OnEquipmentChanged`, `PlayerStat.OnLevelUp`/`OnExperienceChanged`, `TutorialManager.OnStepChanged`/`OnTutorialCompleted`, `QuestManager.QuestAccepted`/`QuestProgressChanged`/`QuestCompleted`/`MainQuestUnlocked`, `WorldDomainEvents.WorldObjectChanged` (mới). Player position/di chuyển đơn thuần **không** làm dirty. `GameSessionManager.MarkDirty()` tự no-op khi `IsRestoring == true` nên toàn bộ restore path (kể cả seed New Game) không bao giờ dirty giả. | Phase 9 |
| D-018 | Settings ownership | Accepted kiến trúc | Shared SettingsService, hai navigation UI riêng | Phase 1 |
| D-019 | Production world scene topology | **Accepted — 2026-09-07** | `MapNhat` là world scene production chính thức đầu tiên (nhiều scene, không phải một scene duy nhất dùng chung với DemoScene). `DemoScene` tiếp tục là integration playground, không đổi vai trò. Save tiếp tục dùng stable `areaId`/spawn ID, không hard-code tên scene vào domain save. | Trước production world |
| D-020 | Data loading backend | **Accepted — 2026-08-22** | Domain phụ thuộc `IItemResolver`; `ResourcesItemResolver` là backend migration ban đầu | Phase 4 |
| D-021 | Definition authoring reference | **Accepted — 2026-08-22** | Typed asset reference trong Inspector (`ItemSO`/`EquipmentItemSO`), stable `itemId` tại save/runtime boundary | Phase 4–7 |
| D-022 | Legacy item ID convention | **Accepted — 2026-08-22** | Giữ nguyên 60 legacy underscore itemId hiện có (`sword_lvl1`, `body_lvl9`, ...) làm stable ID chính thức cho content hiện có; **không** bulk rename. Convention dot-namespace (`item.weapon.sword.001`) chỉ áp dụng cho item MỚI thêm sau Phase 4. Validator tiếp tục báo Warning (không phải Error) cho các legacy ID này. | Phase 4 |
| D-025 | Save migration strategy | **Accepted — 2026-08-23** | `SaveMigration`/`ISaveMigrationStep` chạy chuỗi N→N+1 additive-default (không parse raw JSON riêng từng version) tận dụng việc `JsonUtility` bỏ qua field lạ/thiếu. Chạy in-memory tại `FileSaveSlotRepository.TryLoadValid`, không bao giờ rewrite file trên đĩa; chỉ save thật (ghi mới) mới nâng version trên đĩa. Save cũ hơn `SaveMigration.MinimumSupportedVersion` (hiện = 1) hoặc mới hơn `CurrentSaveVersion` vẫn là `IncompatibleVersion`, không đoán shape. | Phase 10 |
| D-026 | Player build GUI verification trong môi trường này | **Accepted — 2026-08-23** | Windows Player build tự thân thành công (0 error/warning, `Player.log` init sạch), nhưng cửa sổ game không thể được điều khiển/chụp màn hình đáng tin cậy qua computer-use automation hiện có trong môi trường này (window rect hợp lệ từ Win32 API nhưng không khớp nội dung nhìn thấy được trong screenshot). Đây là giới hạn tooling môi trường, không phải lỗi code. Click-through smoke test (New Game→DemoScene→Save→Return→Continue→Quit) cần chạy thủ công bởi user/Codex trên máy thật. | Phase 10 |
| D-027 | Save Game slot-picker semantics | **Accepted — 2026-08-23** | Pause Menu "Save Game" mở slot picker thay vì ghi thẳng vào `ActiveSlotId`. Slot Empty ghi trực tiếp; slot Valid/Corrupted/IncompatibleVersion đều bắt buộc `OnSaveSlotConfirmationRequired` trước khi ghi (không có ngoại lệ im lặng cho bất kỳ status nào). Ghi thành công vào slot khác `ActiveSlotId` hiện tại ("Save As") tự động chuyển `ActiveSlotId` sang slot đó qua `GameSessionManager.SetActiveSlotId` — không reset `IsDirty`/`IsRestoring`/play-time base, chỉ đổi nhãn session. `DeleteSlot` không tự hỏi xác nhận (UI phải tự hỏi trước khi gọi, giống `MainMenuController.DeleteSlot`); xóa slot đang active không phá session đang chạy, save tiếp theo vào slot đó tự nhiên được coi là Empty vì không có autosave (D-012) nào có thể nhắm nhầm vào slot vừa xóa. | Phase 10 |
| D-028 | Unified gameplay HUD và quick bar | **Accepted mở rộng — 2026-09-22** | Gộp Health, Stamina, EXP, 8 quick slot, Stat và Map vào HUD đáy màn hình. Quick bar gán item bằng stable `itemId`, kéo từ Inventory vào slot, chọn bằng click/phím 1–8, hiển thị tổng quantity từ Inventory và lưu assignment + selected index. Assignment không trỏ trực tiếp vào inventory slot nên vẫn ổn định khi swap/stack; item hết quantity vẫn giữ assignment mờ để tự phục hồi khi có lại. | Content production |
| D-029 | Supplemental top-left player status HUD | **Accepted từ yêu cầu — 2026-08-25** | Thêm HUD riêng ở góc trái trên hiển thị Avatar mặc định, Health, Stamina xanh lá và Level; không di chuyển hoặc xóa dữ liệu tương ứng khỏi unified HUD dưới. `PlayerHUDController.SetAvatar` chỉ là presentation hook. Upload/chọn avatar, quyền truy cập file, validation ảnh và persistence chưa thuộc phạm vi quyết định này. | Content production |
| D-030 | Runtime cursor presentation | **Accepted từ yêu cầu — 2026-08-26** | Một `GameCursorManager` application service sở hữu `Cursor.SetCursor`, load tám texture từ `Resources/UI/Cursors` và phân loại hover từ component hiện có. Resource node author `ResourceHarvestType`; unavailable/out-of-range dùng Blocked. Cursor chỉ presentation, không sở hữu combat, quest, proximity interaction hay persistence. | Content production |
| D-031 | Data-driven resource harvesting | **Accepted từ yêu cầu — 2026-08-26** | Mining/Chopping dùng hit và `harvestDamage` độc lập combat; cả Mining, Chopping và Gathering đều flash silhouette trắng khi tương tác mà không tắt/bật sprite. Gathering click trong phạm vi rồi khóa 1–1.5 giây. `ResourceNodeDefinition` sở hữu loại khai thác, HP, `requiredToolType` (mặc định None), loot table nhiều entry và UTC respawn. Khi thu hoạch xong, node ẩn toàn bộ visual/collider thay vì dùng depleted sprite và tự hiện lại đúng hạn. Loot icon hiển thị ở kích thước lớn, rơi/bay tới Player, được kiểm tra sức chứa như một transaction và chỉ commit Inventory khi đến Player; thiếu chỗ thì node không bị tiêu thụ. Không tự chạy Player đến node. | Content production |
| D-032 | NPC world interaction input | **Accepted từ yêu cầu — 2026-08-26; cập nhật 2026-09-29** | NPC không bind action `Gameplay/Interact`/phím E. Khi Playing, hover collider NPC trong phạm vi hiển thị Talk cursor; nhấn chuột trái gọi capability tương tác của NPC. Ngoài phạm vi dùng Blocked và không tự chạy Player. **Cập nhật 2026-09-28:** `TraderNpcInteractionUI.Refresh()` và `QuestNpcInteractionUI.Refresh()` không còn hiện bảng prompt "LEFT CLICK — TALK"/"LEFT CLICK — ACCEPT/TURN IN <quest>" khi đứng gần NPC nữa (đồng bộ cho mọi loại NPC theo yêu cầu) — Talk cursor + HoverOutline (D-055) đã đủ báo hiệu tương tác được, `TryInteract()`/click trái vẫn hoạt động y nguyên. Marker quest phía trên đầu NPC dùng asset pixel-art lớn `quest_available_marker` (`!`) và `quest_turnin_marker` (`?`) thay cho TMP glyph nhỏ; Image được đặt trên child UI riêng để không tranh `CanvasRenderer` với TMP và tự fallback về glyph lớn nếu sprite Resources chưa load/import được, nên marker không được phép biến mất chỉ vì lỗi asset. Feedback status dưới chân NPC như `Accepted...`, `Completed...` và lỗi turn-in bị ẩn hoàn toàn; kết quả transaction vẫn do Quest service xử lý như cũ. | Dialogue content production |
| D-033 | Persistent chest interaction | **Accepted từ yêu cầu — 2026-08-26** | Chest dùng Interact cursor và chuột trái trong phạm vi, không bind phím E. Animation mở hoàn tất trước loot presentation; Inventory và persistent opened state chỉ commit sau khi loot bay tới Player. Capacity failure không tiêu thụ reward và chest vẫn retry được. | Content production |
| D-034 | Gameplay Timeline Scene 01 | **Accepted từ yêu cầu — 2026-09-08** | Sau Intro, khóa input và dùng chính GameObject `Intro`/`Assets/Timeline/IntroTimeline.playable` để điều khiển Player đi từ trái sang phải qua cầu. Mỗi phân cảnh là Group Track rõ ràng trong cùng Timeline; chưa thêm NPC/camera/dialogue ở bước này. | Gameplay Timeline content |
| D-034 | Compact scrollable QuestTracker | **Accepted, revised theo yêu cầu — 2026-09-22** | Tracker là HUD không background/board/dim, target `1920×1080`; header có chevron, icon quest, TMP `QUESTS` và đường vàng. Nhấn header mở/đóng toàn bộ danh sách. Quest đang track xếp Main → Side → Daily, hiển thị icon category, icon objective, progress/READY và cuộn khi vượt chiều cao; QuestLogWindow giữ nội dung đầy đủ. Daily category chỉ là presentation metadata. Debug quest vẫn chỉ tồn tại trong Editor/Development Build, không persist hoặc làm session dirty. | Content production |
| D-035 | QuestLogWindow 1920 redesign | **Accepted, revised — 2026-09-23** | Quest Log là cửa sổ giữa màn hình `560×340` trên Canvas `800×600`, có list ScrollRect/Viewport/Mask/Scrollbar, icon category/objective, tracked pin, reward summary và hành động Track/Abandon. Hierarchy authoring nằm trong `GameplayUIRoot.prefab`; TMP giữ text động, board không bake nội dung quest hoặc action-button frame, để trạng thái ẩn Button loại bỏ đồng thời cả viền lẫn chữ. | Content production |
| D-035 | Fishing data, inventory và minigame contract | **Accepted từ yêu cầu — 2026-09-20** | Fish definition dùng stable `itemId` + icon; mỗi cá bắt được là instance không stack có GUID/cân nặng/giá trị riêng trong Inventory chung. Inventory đầy chặn bắt đầu. Waiting khóa gameplay nhưng world chạy; minigame pause world qua `GameStateManager`; miss hook trở lại waiting; mất tiếp xúc làm giảm progress. | Fishing content production |
| D-036 | Quest tracking và abandon contract | **Accepted từ yêu cầu — 2026-09-22** | Tối đa một quest Active/Ready được track và persist bằng stable quest ID; untrack không đổi progress. Abandon xóa toàn bộ runtime progress, chỉ áp dụng cho quest có giver NPC, và quest chỉ có thể được nhận lại từ đầu qua đúng giver NPC. | Quest content production |
| D-037 | Fixed-plot farming contract | **Accepted từ yêu cầu — 2026-09-22** | Farming dùng các ô đặt sẵn, không xới/tưới ở scope đầu. Chọn `SeedItemSO` từ quick bar rồi click ô trống trong tầm để trừ một seed và gieo. Crop lớn theo UTC kể cả khi app đóng, stage tính từ definition + `plantedAtUtcTicks`. Chỉ crop mature nhận harvest; capacity được kiểm tra trước, loot rơi/bay vào Player rồi mới commit Inventory và trả plot về Empty. Hover hợp lệ highlight nhẹ. Click farming bị tiêu thụ như non-combat interaction và không kích hoạt attack/stamina/`PlayerAttacked`. | Farming content production |
| D-038 | QuestAcceptPopup 1920 redesign | **Accepted, revised — 2026-09-23; cập nhật 2026-09-27** | Quest Accept là popup dọc giữa màn hình `320×400` trên Canvas `800×600`, dùng board charcoal/walnut, viền antique gold mảnh và sapphire tiết chế đồng bộ HUD. Category, objective và reward icons cùng toàn bộ text là dữ liệu động trên hierarchy prefab thật; board không bake reward socket. Nút Accept/Decline dùng hai sprite nền riêng, không bake vào board, để designer tự do chỉnh RectTransform; label vẫn là TMP runtime. Popup chỉ presentation và giữ nguyên callback Accept/Decline, quest progression và save contract hiện có. | Quest content production |
| D-039 | Inventory dark reskin, dynamic currency footer và item tooltip | **Accepted từ yêu cầu — 2026-09-23; cập nhật 2026-09-29** | Inventory dùng palette walnut/charcoal/gold/sapphire đồng bộ gameplay HUD; board không bake item data hoặc currency box. `CurrencyRow` chỉ hiện badge cho currency có dữ liệu (hiện tại chỉ Gold), không giữ placeholder rỗng. Hover `InventorySlotUI` mở tooltip prefab-authored với icon, type/equipment slot, stat modifiers, stack và description động; tooltip ưu tiên ngoài mép Inventory, tự clamp trong Canvas và ẩn khi pointer exit/drag hoặc khi slot bị disable do đóng Inventory/Shop/Crafting (không phụ thuộc `PointerExit`). Navigation, drag/drop, equipment, stable item ID và save contract không đổi. | Inventory content production |
| D-040 | Unified Inventory board và idle character preview | **Accepted từ yêu cầu — 2026-09-24; cập nhật layout v5** | Inventory dùng board landscape liền khối gần ảnh tham chiếu: đúng 7 equipment socket quanh character, stats trái, grid scroll 6x5 và đúng một Gold well phải. Item/equipment dùng chung slot phẳng viền mảnh; slot equipment trống có silhouette loại item runtime và tự ẩn khi equip; stats là TMP runtime 2x3 đọc `PlayerStat`. Character preview render chính Player runtime trong Hierarchy bằng camera phụ/RenderTexture; Animator tạm chạy idle unscaled khi Inventory mở và được trả về update mode cũ khi đóng. Preview/UI không mutate equipment/save. | Inventory presentation |
| D-041 | Dark Light Fantasy UI System | **Accepted từ yêu cầu — 2026-09-25** | Lấy Inventory v5 làm master visual language cho gameplay UI: charcoal/walnut, viền vàng mảnh, sapphire tiết chế, Digital Disco, slot phẳng và safe spacing 4/8/12/16. `DarkLightFantasyUIStyleGuide.md` là nguồn chuẩn; không duy trì scene Style Guide. Migration từng UI giữ nguyên controller, callback, GameState và data ownership. | UI presentation migration |
| D-114 | Inventory bookmark filters và Quick Assign 1–4 | **Accepted — 2026-10-07** | Độ lại bố cục `InventoryUIController.prefab`, thêm bookmark `ALL/WEAPON/RESOURCES/FOOD/POTION`, nhưng giữ Style Art Inventory v5 hiện tại làm chuẩn tuyệt đối về palette vàng cổ–nâu ấm, độ sáng, nét viền, sapphire góc, pixel density và material; không chuyển sang một style tối mới. Bốn ô Quick Assign trong Inventory mirror `QuickBarManager` index 0–3, không giảm contract tám slot của D-028 và không đổi save schema. Category dùng metadata definition, không suy từ tên/folder; Seed/Bait vào Resources, Armor vẫn truy cập qua All. | Inventory presentation/content metadata |
| D-042 | NPC buy/sell quote from ItemSO | **Accepted từ yêu cầu — 2026-09-25** | Mọi ItemSO trong `Resources/Items` author `MinBuyPrice`/`MaxBuyPrice` và `MinSellPrice`/`MaxSellPrice`. Shop chỉ mua item nằm trong stock hoặc là output recipe do cùng NPC cung cấp. Domain roll unit-price trong khoảng inclusive khi item được chọn/thả và giữ quote cố định tới khi xác nhận, đổi item hoặc đổi quantity; UI không tự quyết định giá và giao dịch vẫn atomic. Asset cũ có range 0 fallback về ShopStockEntry để bảo toàn content hiện tại. | Commerce UI/data |
| D-044 | Per-NPC Buy/Sell ItemSO catalogs | **Accepted từ yêu cầu — 2026-09-25** | Mỗi ShopDefinition có hai danh sách ItemSO độc lập: Buy Items quyết định item hiện trong Buy Tab, Sell Items quyết định item NPC chấp nhận từ Sell Tab. Output recipe của cùng NPC vẫn là sell eligibility bổ sung. Stock itemId/price cũ chỉ là compatibility fallback; content mới thêm bằng cách kéo ItemSO vào danh sách, không sửa manager/UI code. | Commerce content authoring |
| D-045 | Commerce board/runtime element separation | **Accepted từ yêu cầu — 2026-09-25** | Shop/Crafting board chỉ chứa outer frame và panel cấu trúc. Inventory Commerce dùng runtime `InventorySlotUI`, lấy cùng capacity từ `InventoryUIController/GridSlot`; vùng nhìn 6×5 nằm trong ScrollRect/Viewport và cuộn dọc tới toàn bộ capacity. BUY/SELL tab, BUY/SELL/CRAFT action, quantity controls, close, text và icon là object/sprite riêng, tuyệt đối không bake vào board. Crafting category list là ScrollRect không scrollbar hiển thị và không bake row. Button sprite phải là pixel art point-filtered đồng bộ Inventory, không dùng vector/HD art. | Commerce UI presentation |
| D-046 | Editable Shop/Crafting authoring prefabs | **Accepted từ yêu cầu — 2026-09-25** | `ShopWindow.prefab` và `CraftingWindow.prefab` là hai asset authoring độc lập; `GameplayUIRoot.prefab` sử dụng nested prefab instance để mọi chỉnh sửa RectTransform/Text/Icon/Button trong Prefab Mode phản ánh trực tiếp vào runtime. Builder chỉ dùng khi chủ động rebuild toàn bộ và có thể ghi lại layout đã author thủ công. | Commerce UI authoring |
| D-047 | Compact dynamic Dialogue presentation | **Accepted từ yêu cầu — 2026-09-25; thu gọn theo runtime review** | Dialogue dùng frame dark-fantasy pixel-art bán trong suốt, bottom-center, hiển thị ở 50% kích thước authoring `700×270` trên Canvas `800×450`. Node không có choice cho body chiếm safe area lớn; node có choice chia body phía trên và tối đa 4 dòng choice phía dưới. Choice là text-click target không có button frame thường trực; viền vàng mảnh chỉ hiện khi hover/focus và phải reset khi đóng/chuyển/mở lại dialogue. Speaker name nằm trong nameplate phải dưới; mọi TMP auto-size/clamp và không được tràn frame. Asset không bake text hay choice. | Dialogue UI presentation |
| D-048 | Shared Intro/Gameplay dialogue visual language | **Accepted từ yêu cầu — 2026-09-25** | `IntroCutscene` giữ controller, Timeline, video và Skip/Next semantics hiện có nhưng dùng cùng `dialogue_frame_v4` dark-fantasy pixel-art với Dialogue gameplay. Speaker/body là TMP runtime trong safe area. NEXT/SKIP SCENE/SKIP INTRO dùng chung một button background pixel-art riêng, không bake label; hover/pressed do Unity Button điều khiển. | Intro cinematic presentation |
| D-049 | Tutorial overlay Dark Inventory Style migration | **Accepted từ yêu cầu — 2026-09-26** | `TutorialOverlayRoot/InstructionPanel` dùng board mới `tutorial_instruction_panel_v1.png` (Dark Inventory Style), giữ RectTransform `360×92`. Board chỉ là background/frame; `Header` là TMP/Digital Disco thật (không bake wordmark bitmap, không tái dùng banner LightFantasy cũ) và `InstructionText`/`SkipButton` tiếp tục là object runtime riêng `72×28`. `TutorialOverlayUI` ẩn `InstructionPanel` khi `GameStateManager.CurrentState == GameState.GameplayMenu` (ví dụ Character Popup) để tránh đè lên overlay khác đứng sau nó trong sibling order của `GameplayUIRoot`; đây chỉ là presentation gate, không đổi `TutorialManager`, step binding, Skip callback hay save/progression contract. **Cập nhật 2026-09-28:** `SkipConfirmation/Dialog` (hộp thoại "SKIP TUTORIAL?") đổi từ asset LightFantasy cũ (`tutorial_skip_dialog_hd.png`, nút `landing_action_button`/`slot_delete_button` kiểu hover-sprite-swap) sang tái dùng đúng asset Dark Inventory Style đã có: board `session_confirmation_board_v3.png` (cùng asset SessionUX ConfirmationPopup) + nút `dialogue_action_button_v1.png` kiểu ColorTint (cùng công thức màu Save/Cancel ở Settings) — không gen asset mới. Title/Message đổi từ chữ nâu đậm (dành cho nền giấy sáng cũ) sang chữ kem sáng cho nền than mới. `TutorialOverlayLightFantasySkinBuilder.cs` đã cập nhật khớp; `InstructionPanel`/`SkipButton` của nó giữ nguyên, không đổi. | Tutorial UI presentation |
| D-050 | Quest Log Dark Inventory Style board và Single sprite import fix | **Accepted từ yêu cầu — 2026-09-26** | `QuestLogWindow/Window` dùng board mới `quest_log_board_v1.png` (Dark Inventory Style), giữ RectTransform `560×340` với `QuestListPanel 190×270`/`QuestDetailPanel 330×270` không đổi. Board chỉ chứa outer frame, nền hai vùng và divider; quest row, scrollbar, title, category/status, objective, reward, Track/Abandon và CloseButton tiếp tục là object runtime riêng, không bake vào board. `QuestLogWindowPrefabBuilder.Load` được sửa để luôn ép `SpriteImportMode.Single` + Point filtering bất kể trạng thái import mặc định của Unity — asset trước đó bị Unity tự nhận diện thành nhiều sub-sprite (`spriteMode: Multiple`) và code cũ chỉ kiểm tra `textureType`/`mipmapEnabled` nên bỏ qua việc sửa `spriteImportMode`, khiến board có thể render nhầm một mảnh sprite phụ 6×24 thay vì toàn bộ art 1120×680. | Quest Log UI presentation |
| D-051 | Character Popup/Tutorial sprite-rect trim fix và layout tuning theo Game View review | **Accepted từ yêu cầu — 2026-09-26** | Phát hiện `SpriteImportMode.Single` luôn bỏ qua rect tùy chỉnh ghi vào `spritesheet` (đã kiểm chứng thực nghiệm) và luôn dùng toàn bộ canvas làm sprite rect; ba bitmap `character_stat_section_v1.png`, `character_inner_title_v1.png`, `tutorial_instruction_panel_v1.png` đều có padding trong suốt quanh art thật nên phần padding bị tính vào vùng 9-slice/stretch, ép hình thật co lại. Fix bằng `SpriteImportMode.Multiple` với đúng 1 sprite entry và rect crop đo bằng pixel (không chỉnh bitmap gốc). Đồng thời tinh chỉnh layout theo review Game View 1920×1080: Character Popup `CloseButton` chuyển thành con trực tiếp của `Window` (Top Right, `(-30,-30)`, 34×34) để không đè ornament góc outer board; `TitleFrame` Y=132, `LevelBadge` Y=94; 4 stat section đổi kích thước/khoảng cách còn `Vitals 350×54@Y51`, `Combat 350×72@Y-16`, `Mobility 350×58@Y-85`, `Recovery 350×50@Y-143` (gap 4px); text trong section dùng `Header` cao 16 tại `height/2-10`, `Labels`/`Values` cao `height-24` tại Y=-6 với `lineSpacing=1` (bỏ công thức cũ `lineSpacing=12` gây tràn frame); Equipment slot label còn `74×14` tại `(0,-34)`. Tutorial `InstructionPanel`: `Header` Anchor Top Center/Pivot Center `120×20@(0,-9)`; `InstructionText` Anchor/Pivot Middle Left `245×32@(18,-5)` alignment Midline Left; `SkipButton` Anchor/Pivot Middle Right `72×28@(-48,-5)` với label stretch-fill để căn giữa tuyệt đối. Không đổi `CharacterPopupUI`, `TutorialOverlayUI`, callback hay GameState lifecycle. | Character Popup & Tutorial UI presentation |
| D-052 | Minimap + FullMap dùng camera runtime thay vì bitmap map | **Superseded bởi D-053 — 2026-09-26** | Minimap (góc phải, luôn hiện khi `GameState.Playing`) và FullMap (`GameplayMenuPage.Map`, mở bằng phím `M` hoặc `QuickSlotMap`) đều render bằng một Camera orthographic tạo runtime (theo pattern có sẵn của `InventoryCharacterPreviewUI`, không phải Camera author sẵn trong scene) ghi vào `RenderTexture` hiển thị qua `RawImage`; Player xuất hiện trên map vì camera nhìn thẳng xuống vị trí Player thật, không cần marker tổng hợp riêng. `MinimapController` bám theo Player với orthographic size nhỏ cố định; `FullMapController` khởi tạo khung hình vừa đúng bounds `BorderMap` (đo `Collider2D.bounds` runtime, không hardcode), cho zoom bằng lăn chuột (`IScrollHandler`, đổi `orthographicSize`, clamp trong khoảng `[fit×0.2, fit]`) và tự kẹp vị trí camera trong bounds. Thêm `MapZoneManager`/`MapZoneTrigger` (tách biệt hoàn toàn khỏi `AreaTriggerZone`/`AreaZoneRegistry` vốn phục vụ Tutorial "reach area"/quest direction, để tránh side-effect) theo dõi tên khu vực hiện tại cho label trên Minimap, mặc định "Heart Village" cho map hiện có tới khi có `MapZoneTrigger` con chia nhỏ khu vực. Ngày hiển thị trên Minimap lấy trực tiếp từ `DateTime.Now` (định dạng `d MMM`, ví dụ "26 Sep") — không xây hệ thống lịch/mùa giả lập riêng vì người yêu cầu chọn tỷ lệ 1 ngày thật = 1 ngày game, khớp trực tiếp với UTC thật D-037 đang dùng cho crop. UI hiện dùng placeholder trơn (không sprite khung/la bàn/nút zoom); asset Dark Inventory Style thật cho khung Minimap, la bàn góc, nút zoom +/- và style CloseButton FullMap cần Codex gen sau, không ảnh hưởng logic camera/zoom/zone bên dưới. | Map/Minimap UI & world systems |
| D-054 | Dev Panel QA/demo tool | **Accepted từ yêu cầu — 2026-09-28** | `DevModeSettings` ScriptableObject (`Assets/Settings/Debug/DevModeSettings.asset`, mặc định `IsDevModeEnabled = false`) là cổng duy nhất bật/tắt `DevPanelController` — không có compile-symbol guard (`UNITY_EDITOR`/`DEVELOPMENT_BUILD`) vì mục đích là demo bằng `.exe` build sẵn cho giáo viên, không phải chống cheat cho người chơi thật. `DevPanel` là prefab instance (`Assets/Prefabs/UI/Debug/DevPanel.prefab`) con của `_UI/GameplayUIRoot` trong scene `Bootstrap` (persistent HUD) — **cập nhật 2026-09-28**: chuyển từ dựng hoàn toàn runtime sang authoring prefab hand-editable, cùng contract với D-046 (Shop/Crafting): `DevPanelPrefabBuilder.cs` (`Tools/ProjectGame2D/UI/Build Dev Panel`) dựng 1 lần toàn bộ shell cố định (nút, input field, toggle, RectTransform/vị trí/kích thước panel) thành prefab thật, sau đó chỉnh trực tiếp trong Prefab Mode; chạy lại Build sẽ ghi đè mọi chỉnh sửa thủ công. `DevPanelController` chỉ giữ `[SerializeField]` tham chiếu tới các element đã author (không tự tạo GameObject cho phần cố định nữa); các nút cố định dùng UnityEvent persistent listener trỏ vào method public trên controller (theo pattern `UnifiedHudAuthoring`). Riêng danh sách Teleport (spawn point + NPC) vẫn phải sinh runtime vì nội dung đổi theo scene/session, không thể author cứng vào prefab. Nút toggle "DEV" nằm ngay dưới Minimap (anchor top-right, `anchoredPosition (-18,-142)`). Panel gọi thẳng API có sẵn — không sở hữu logic mới: `PlayerStat.AddExperience/RestoreProgression/RestoreHealth/RestoreStamina`, `InventoryManager.AddItem/TryAddFish/AddGold`, `Player.WarpTo` (mới, set `Rigidbody2D.position` + clear velocity), `SpawnRegistry.GetSpawnIds` (mới, liệt kê ID có sẵn), `QuestNpcInteractionUI.NpcId`/`TraderNpcInteractionUI.NpcId` (mới, getter public cho field `_npcId` sẵn có, dùng để quét toàn bộ NPC trong scene và teleport tới, label hiển thị role qua bảng tra cứu tĩnh `NpcRoles` trong `DevPanelController`). Spawn Item tự phân biệt `FishDefinitionSO` (bắt buộc qua `TryAddFish` với weight roll ngẫu nhiên trong khoảng definition, không dùng `AddItem` vì generic path chủ động từ chối fish để không mất `instanceId`/weight) và mọi `ItemSO` khác (`AddItem` bình thường — cover cả equipment, crafting material, seed farming, fishing bait). Thêm `PlayerStat.IsInvulnerable` (God Mode, check đầu `ReceiveDamage`) — không đổi hành vi mặc định vì default `false`. Toàn bộ text UI bằng tiếng Anh theo đúng quyết định ở `Typography.md` (font không hỗ trợ đủ dấu tiếng Việt mở rộng). Đây là công cụ QA/demo, không phải gameplay feature: spawn item không đi qua quest reward/crafting output/drop table thật, không thay đổi vòng lặp thu thập item ở production. **Checklist bắt buộc trước khi build bản nộp/phát hành cho người khác chơi: set `DevModeSettings.asset` → `IsDevModeEnabled = false`.** | Trước mọi build không phải để demo nội bộ |
| D-055 | Hover outline cho vật thể tương tác được | **Accepted từ yêu cầu — 2026-09-28; mở rộng 2026-09-28** | Viền trắng silhouette quanh sprite khi cursor hover vật tương tác được (giống Stardew Valley), tách biệt hoàn toàn khỏi Talk cursor (D-030) — cả hai cùng dùng chung tín hiệu hover nhưng là hai presentation riêng. `HoverOutline.shader`/`HoverOutline.mat` (`Assets/Resources/World/`) vẽ viền N-texel quanh alpha silhouette bằng cách sample alpha 8 pixel lân cận, giữ nguyên pixel bên trong sprite (không tint toàn bộ) — cùng kỹ thuật CGPROGRAM/swap-material như `ResourceNodeWhiteFlash.shader` đã dùng cho hit-flash. `HoverOutline.cs` (component generic, `[RequireComponent(SpriteRenderer)]`) chỉ có `SetHighlighted(bool)` swap `sharedMaterial` giữa gốc và outline — không sở hữu logic hover/interaction. `GameCursorManager.ResolveCursor()` là nơi DUY NHẤT gọi `SetHighlighted`: mỗi frame tắt outline đang bật rồi tìm `HoverOutline` qua `collider.GetComponentInParent` trên chính target đã resolve (chỉ khi target khả dụng và trong tầm, tức không hiện outline khi cursor là Blocked) — không có branch riêng theo từng loại interactable, nên vật thể tương lai (farm crop, gathering node, chest, pickup...) chỉ cần gắn thêm component `HoverOutline` vào GameObject có `SpriteRenderer` là tự động hoạt động, không phải sửa `GameCursorManager`/`GameCursorTargetResolver`. Đã gắn cho toàn bộ 9 NPC (`QuestNpcInteractionUI`/`TraderNpcInteractionUI`) và điểm câu cá `FishingSpotInteractable` (`Wooden_FishingRod`) trong `MapNhat`. Việc tắt bảng "LEFT CLICK — TALK" ở D-032 (cập nhật 2026-09-28) làm outline này trở thành tín hiệu hover chính cho NPC dialogue-first. **Mở rộng 2026-09-28:** `FarmPlot` (21 ô ở `MapNhat`) đổi từ tự tint màu crop sang dùng chung `HoverOutline` (field `_cropOutline` trên `CropVisual` child) khi có cây trồng — bỏ hẳn field `_highlighted`/logic tint màu cũ trong `ApplyVisual`. Ô đất trống vẫn giữ nguyên `_emptyPlotHighlight` (sprite highlight tile) vì không có silhouette cây để vẽ viền quanh — hai cơ chế song song có chủ đích, không phải thiếu nhất quán. `ContentAuthoringGuide.md` (mục Resource node authoring + Persistent world entity authoring) đã ghi nhắc gắn `HoverOutline` khi tạo resource node/chest/pickup mới. **Cập nhật 2026-11-26 (owner):** `FarmPlot` giờ có sprite đất riêng (`Plants_34`, rect nới 1px + custom full-rect outline để viền không bị cắt) nên ô trống cũng dùng `HoverOutline` trên sprite đất (`_plotOutline`); `_emptyPlotHighlight`/`EmptyHighlight` đã bỏ. Sprite đất ẩn khi có crop và hiện lại khi plot Empty. | World/interactable content production |
| D-053 | Minimap + FullMap đổi sang ảnh map tĩnh bake sẵn (thay Camera+RenderTexture của D-052) | **Accepted từ yêu cầu — 2026-09-26; overlay order fix — 2026-09-29** | Sau khi thấy Camera runtime (D-052) tạo cảm giác lạ so với RPG 2D thông thường (tỉ lệ khung hình lệch, dễ ra viền đen, chi phí render mỗi frame), đổi sang kiến trúc chuẩn của thể loại: `Tools/ProjectGame2D/UI/Bake Map Snapshot` (`MapSnapshotBaker.cs`) dùng Camera tạm trong Editor chụp một lần toàn bộ `BorderMap` (tự ẩn Player lúc chụp) thành `Assets/Resources/UI/Map/map_snapshot.png`, import Single sprite Point filter. Minimap (`MinimapController`) hiển thị `RawImage` cuộn theo Player qua `uvRect` (không phải camera sống), crop trong một `Mask` hình tròn (sprite tròn vẽ runtime bằng `RuntimeCircleSprite`, không phải bitmap — chờ Codex gen frame thật); marker vị trí tính bù khi crop bị kẹp ở rìa bản đồ để luôn đúng. FullMap (`FullMapController`) hiển thị nguyên `Image` chứa cả ảnh, scale theo kiểu "cover" để phủ kín 1920×1080 không viền đen, zoom bằng lăn chuột đổi `localScale` trong `RectMask2D`. Cả hai dùng chung `MapWorldBounds` (đo `BorderMap.Collider2D.bounds` runtime) để map world position → normalized (0..1) cho icon Player hình thoi riêng (không phải sprite Player thật). Sửa 2 bug trong lúc build: (1) Minimap "đơ" do `_hasBounds` chỉ check một lần trong `OnEnable` — thua race lúc `MapNhat`/`BorderMap` chưa load xong khi Minimap (sống trong Bootstrap) đã enable — fix bằng tự retry mỗi `LateUpdate` cho tới khi tìm thấy; (2) FullMap ra viền đen 2 bên do dùng công thức "contain" (`Mathf.Max`) thay vì "cover" (`Mathf.Min`) khi so khớp aspect ratio bounds map với viewport. Không đổi `GameStateManager`, phím `M`, hay lifecycle `GameplayMenuPage.Map`. **Cập nhật 2026-09-28:** thêm kéo (pan) cho FullMap — `FullMapController` implement thêm `IBeginDragHandler`/`IDragHandler`, cộng dồn `eventData.delta` (chia `Canvas.scaleFactor` để ra đúng 1:1 pixel) vào `anchoredPosition` của `_mapImage`. `ClampPan` giới hạn offset trong nửa phần chênh lệch giữa kích thước ảnh đã zoom (`rect.size * _zoom`) và kích thước viewport, nên ảnh không bao giờ lộ khoảng trống ngoài rìa; gọi lại `ClampPan` mỗi lần đổi zoom (kể cả zoom ra) để tự kéo vị trí đang xem về trong biên hợp lệ. Trước đó chỉ có zoom bằng lăn chuột, không kéo được nên zoom lên không thấy hết được các góc bản đồ. **Overlay fix 2026-09-29:** khi `GameplayMenuPage.Map` mở, `UnifiedGameplayHUD` nested root và `MapPopup` được đưa lên cuối sibling order để FullMap che QuestTracker; riêng `QuestDirectionIndicator` có presentation guard gọi `HideAll()` và ngừng update trong suốt lúc Map mở vì indicator tự tái kích hoạt marker mỗi frame. Đóng Map tiếp tục quest update bình thường, không làm mất trạng thái tracking. | Map/Minimap UI & world systems |
| D-054 | MainMenu chuyển từ Light Fantasy bình minh sang Dark Inventory Style | **Accepted từ yêu cầu — 2026-09-26** | Override quyết định trước đó (D-041/`DarkLightFantasyUIStyleGuide.md` §Mục tiêu và `UIAndInteractionFlows.md` §MainMenu visual direction), vốn giới hạn Dark Inventory Style (charcoal/walnut/gold mảnh, theo Inventory v5) chỉ cho gameplay UI và quy định rõ MainMenu dùng "Light Fantasy bình minh" (gỗ sồi ấm, xanh hoàng gia, viền vàng bình minh) — "không dùng palette đêm/gothic cho landing page". Theo yêu cầu mới, toàn bộ MainMenu (Landing, SlotPage New Game/Continue, SettingsPage, ConfirmOverlay/ErrorOverlay, LoadingOverlay) sẽ đổi sang cùng charcoal/walnut/antique gold/sapphire tiết chế như gameplay UI, đồng bộ toàn bộ art direction của game. Video background (`mainmenu_background.mp4`) và static keyframe fallback (`mainmenu_new_journey_dawn_v8.png`) **giữ nguyên không đổi** — chỉ các UI board/panel/button chồng lên video (Landing, SlotPage, SettingsPage, Overlays) đổi sang Dark Inventory Style; board tối tạo tương phản trên nền video sáng, không cần Codex đụng tới video. Thực hiện theo từng nhóm UI, Landing trước tiên (xem `Handoffs/ClaudeToCodex.md`). Không đổi `SettingsService`, save-slot contract, confirm flow, hay bất kỳ binding/controller nào — thuần presentation migration giống các UI gameplay đã làm trước đó. | MainMenu UI presentation migration |
| D-055 | Fishing minigame UI Dark Inventory Style production | **Accepted từ yêu cầu — 2026-09-27; cập nhật 2026-09-27** | `FishingFeatureAuthoring.cs` hiện dựng toàn bộ UI (WaitingPanel, BitePrompt, MinigamePanel, MovementTrack, CatchZone, vertical progress Slider track/fill, ResultPanel) bằng `Image` màu phẳng placeholder, chưa từng có bitmap — đây là lượt gen asset đầu tiên cho Fishing UI, áp dụng D-041/`DarkLightFantasyUIStyleGuide.md` (charcoal/walnut nền, viền antique gold mảnh, sapphire tiết chế) làm chuẩn, đồng bộ với QuestTracker/Minimap/Dialogue vốn cũng là HUD overlay trong lúc world vẫn hiển thị. Vì là gen mới không phải reskin, kích thước bitmap không bắt buộc khớp 1:1 pixel logic cũ — Claude được quyền điều chỉnh `sizeDelta`/`Image.Type` (Simple/Sliced) trong authoring script cho khớp tỉ lệ asset thật miễn giữ đúng bố cục 4 state (Waiting/Bite/Minigame/Result) và không đổi `FishingMinigameController`/`FishingMinigameUI` public API, gameplay timing hay `GameState` policy. WaitingPanel/BitePrompt phải giữ alpha bán trong suốt để world vẫn thấy được (theo D-035, world tiếp tục chạy ở Waiting). CatchZone cần 9-slice-safe (chiều cao đổi runtime theo `normalizedSize`, chiều rộng cố định) để không méo khi resize. **Cập nhật sau khi owner review đợt gen đầu (`_v1`, xem screenshot thật):** BitePrompt ring quá phẳng/mỏng, không có độ dày/bevel như các khung vàng khác trong game (Minimap ring, Dialogue frame); MovementTrack chỉ là đường kẻ mảnh với 2 đầu mút trang trí bất cân xứng, không giống một "đường ray"; CatchZone cùng tông màu với track nên gần như vô hình; Slider có đầu mút vàng nặng hơn cả phần fill — tổng thể "thiếu chuyên nghiệp". Owner yêu cầu gen lại **toàn bộ 8 asset** (`_v2`), đồng thời mở rộng `MinigamePanel` từ `520×650` lên `620×780` để gauge có đủ không gian dày/rõ hơn. Bộ `_v2` (+ fix ring `_v3`) verify Play Mode PASS, nhưng owner review tiếp và thấy `MovementTrack`/`CatchProgress` bị lệch khoảng cách trong panel (gap giữa 2 gauge quá lớn so với lề) — đã chỉnh lại toạ độ 1 lần, nhưng owner sau đó quyết định **revert toàn bộ code/prefab/asset Fishing UI về đúng git HEAD** (bản gốc trước khi gen asset, xác nhận qua `git checkout`) thay vì tiếp tục vá. **Hướng đi mới (2026-09-27, vòng 3):** gen lại bộ asset bám đúng 1:1 kích thước logic đã hardcode sẵn trong `FishingFeatureAuthoring.cs` gốc (`500×74`/`150×150`/`520×650`/`150×490`/`128×120`/`46×490`×2/`620×180`) để tích hợp **không cần sửa bất kỳ `sizeDelta`/`anchoredPosition` nào** — loại bỏ hẳn rủi ro lệch bố cục ở gốc. Phong cách đơn giản hơn `_v2` nhưng vẫn giữ 2 bài học đã xác nhận đúng: BitePrompt cần nền bán trong suốt sau ring, CatchZone cần màu tương phản mạnh so với track. Xem chi tiết tại `FishingSystem.md` §Visual direction và `Handoffs/ClaudeToCodex.md`. | Fishing content production |
| D-056 | Fish reveal-on-catch (mystery icon trong minigame) | **Accepted từ yêu cầu — 2026-09-27** | Trong lúc minigame, `FishIcon` di chuyển trong `MovementTrack` không còn hiện đúng sprite của `_selectedFish` (đã roll ngẫu nhiên từ `FishingSpotDefinition.FishTable` ngay khi `BeginMinigame`) — thay bằng 1 icon "cá bí ẩn" chung (`fishing_mystery_fish_icon.png`, Dark Inventory Style, cùng kích thước 62×62 logic, không đổi layout). Loại cá thật chỉ lộ ra ở `ResultPanel` khi bắt thành công (`CompleteCatch`), hiện icon thật của `_selectedFish` cạnh message; thất bại/hết giờ/đầy túi không hiện icon. Việc roll cá vẫn diễn ra y hệt lúc trước (không đổi xác suất/timing), chỉ ẩn thông tin khỏi UI cho tới lúc kết quả — thuần presentation, không đổi `FishingSpotDefinition`/`FishDefinitionSO`/save contract. | Fishing content production |
| D-060 | River fish identity và economy pass | **Accepted từ yêu cầu — 2026-09-28; cập nhật 2026-09-28** | Mười sprite Fish1–Fish10 được đặt display name/description theo silhouette và màu, đổi placeholder ID sang lowercase stable ID, cân bằng weight tổng đúng 100%, khoảng cân nặng và gold/kg theo common→rare progression. Theo yêu cầu tiếp theo, filename và `m_Name` của từng FishDefinitionSO được đổi sang tên cá PascalCase (`AzureMinnow`…`EmberKoi`), nhưng giữ nguyên GUID để không phá reference. Thứ tự rarity cuối cùng lấy từ cột rank do owner cung cấp (1 phổ biến nhất, 10 hiếm nhất); catch rate được ánh xạ `22/18/16/13/10/7/6/4/3/1%`. Khoảng cân nặng được cân lại theo silhouette, Gold/kg được chọn để **giá trung bình mỗi con** tăng liên tục theo rank (`2.00` → `90.00 gold`) mà không tạo giá/kg bất thường; expected value midpoint khoảng `16.40 gold/catch`. Các ID cũ `fish.river.Fish1`…`Fish10` là alias read-compatible qua resolver/lookup; save mới luôn ghi canonical ID. Bảng số liệu chuẩn nằm trong `FishingSystem.md`. | Fishing content production |
| D-057 | PlayerHUD và BottomHUD Dark Inventory Style production | **Accepted từ yêu cầu — 2026-09-28; revert theo yêu cầu — 2026-09-28** | **Đã hoàn tác:** owner review Play Mode thật thấy bộ `_v1` có 2 lỗi (icon Map/Character chìm vào nền socket do cùng tông màu tối; nhánh nối rãnh EXP với thân khung dùng gai đen tạo cảm giác rời rạc so với dây lá liền mạch của bản gốc) và quyết định giữ nguyên UI `LightFantasy` gốc thay vì tiếp tục sửa. Cả 2 prefab (`PlayerHUD.prefab`, `UnifiedGameplayHUD.prefab`) đã `git checkout` về đúng sprite reference gốc (xem `Handoffs/ClaudeToCodex.md` entry `PLAYERHUD_BOTTOMHUD_REVERTED_TO_ORIGINAL_UI` cho danh sách GUID đầy đủ). 10 file `_v1` vẫn giữ trong project (không xoá) để tham khảo/dùng lại sau nếu cần, nhưng không còn prefab nào tham chiếu tới. `PlayerHUDController`/`UnifiedGameplayHudController` không đổi trong suốt quá trình — chỉ Sprite reference bị hoàn tác. Nội dung quyết định gốc (giữ nguyên phía dưới để tham khảo lịch sử): `PlayerHUD.prefab` (Health/Stamina/Avatar/Level) và `UnifiedGameplayHUD.prefab/BottomHUD` (quick slot đáy màn hình, exp bar, nút Map/Character) vẫn dùng 10 bitmap `LightFantasy` gốc (`player_status_frame`, `health_fill`, `stamina_fill_green`, `default_avatar`, `unified_hud_frame`, `quick_slot_background_brown`, `socket_background_round_brown` — dùng chung cho cả LevelBadge của PlayerHUD lẫn Map/Stat button của BottomHUD, `experience_bar_fill_blue_v2`, `map_icon`, `stat_icon`) — chưa từng migrate sang Dark Inventory Style dù các HUD khác (QuestTracker, Minimap, Dialogue, CharacterPopup) đã xong theo D-041. Rút kinh nghiệm từ đợt Fishing UI (D-055): **asset mới phải khớp 1:1 kích thước pixel file gốc**, không đổi bất kỳ `RectTransform`/`Image.Type`/`Slider` hay code layout nào trong `PlayerHUDController.cs`/`UnifiedGameplayHudController.cs` — chỉ thay `Sprite` reference. Theo `DarkLightFantasyUIStyleGuide.md`: charcoal/walnut nền, viền antique gold mảnh, sapphire tiết chế; Health giữ đỏ, Stamina giữ xanh lá, Experience giữ xanh dương (đổi khung/viền, không đổi tông màu fill để giữ ngôn ngữ đọc nhanh trạng thái). Không đổi `PlayerHUDController`/`UnifiedGameplayHudController` public API, `Image.fillAmount` origin, gameplay/stat/save logic — thuần presentation. Xem chi tiết tại `Handoffs/ClaudeToCodex.md`. | Gameplay HUD presentation migration |
| D-058 | Audio SFX system cho MainMenu/IntroCutscene/MapNhat | **Accepted từ yêu cầu — 2026-09-28** | Mở rộng `SoundFXManager` với `PlaySfx(string sfxId, float volumeScale)` resolve clip qua `SoundFXLibrary` (hạ tầng có sẵn nhưng chưa từng dùng), không tạo persistent singleton mới. SFX ID dùng dot-namespace `sfx.<category>.<action>`, file audio tại `Assets/Resources/Audio/SFX/<Category>/`. Toàn bộ catalog, convention và thứ tự triển khai theo phase (UI chung → MainMenu/IntroCutscene → MapNhat gameplay) đã liệt kê đầy đủ tại `AudioSfxSystem.md`. Handoff gen audio Phase A cho Codex tại `Handoffs/ClaudeToCodex.md`. | Phase A SFX |
| D-059 | Fishing cần mồi câu theo tier | **Accepted từ yêu cầu — 2026-09-28** | Override quyết định gốc của `FishingSystem.md` ("click trái vào `FishingSpotInteractable`, không điều kiện tiên quyết"). Giờ bắt buộc có `FishingBaitItemSO` (mới, 3 tier `Small`/`Medium`/`Large`, bán ở `Shop_Dunstan.asset` Buy tab) đang chọn ở Quick Bar (số 1-8, dùng đúng contract quick bar đã có ở `FarmingSystem.md`) với quantity > 0 mới bắt đầu được `GameState.FishingWaiting`; không có mồi hợp lệ hiện thông báo "You don't have any bait to fish with." và không mutate gì. Mồi tiêu đúng 1 đơn vị khi Waiting thực sự bắt đầu (đã qua cả điều kiện mồi lẫn Inventory còn chỗ) -- không tiêu khi Inventory đầy. `FishDefinitionSO` thêm field `RequiredBaitTier`; `FishingSpotDefinition.TryRollFish(FishingBaitTier, out …)` lọc `FishEntries` theo luật permissive (mồi tier cao câu được mọi tier thấp hơn). Không đổi `FishingMinigameController`/`FishingMinigameUI` public API, timing hay state machine ngoài điểm gate mới ở đầu `TryBeginFishing`. Chi tiết đầy đủ ở `FishingSystem.md` §Quyết định gameplay/§Authoring mồi câu mới. | Fishing content |
| D-060 | Farm Storage — kho riêng cho Farming, tách khỏi Inventory chính | **Accepted từ yêu cầu — 2026-09-28; visual grid override — 2026-09-28** | NPC Leofrun (npcId `npc.leofrun`) mở container mới `FarmStorageManager` qua dialogue outcome `commerce.storage` (thêm vào `TraderNpcInteractionUI` cạnh `commerce.shop`/`commerce.crafting` đã có) -- khác với Chest (D-033, cấp thưởng một lần) và khác Inventory chính: đây là kho gửi/rút tự do, không giới hạn thời gian, chỉ nhận `SeedItemSO` hoặc item khớp `CropDefinition.HarvestItem.itemId` nào đó trong `FarmingCatalog` (validate qua `FarmStorageManager.IsFarmingItem`); item khác bị từ chối. Capacity Storage đồng bộ với `InventoryManager.Slots.Count`, chỉ tăng chứ không tự thu nhỏ để bảo toàn save. Save schema V11 (`GameSaveData.farmStorage`, migration `V10ToV11_IntroducesFarmStorage` additive-default) vẫn tương thích vì restore tự mở rộng tới số slot đã lưu. `FarmStorageUI` dùng hai grid cuộn dọc có cùng tổng số ô: cột `Inventory` hiện mọi stack nhưng chỉ Farming item được deposit; cột `Storage` chỉ chứa Farming item. Cùng slot sprite, close sprite và ngôn ngữ pixel-art warm brown/antique gold/sapphire; không có Equipment. Hỗ trợ click và kéo-thả hai chiều để chuyển toàn stack; drop non-Farming item hiện cảnh báo đỏ và không mutate. UI được authoring thành prefab và cài persistent tại `Bootstrap._UI/FarmStorageUI`, nên outcome `commerce.storage` hoạt động trong MapNhat sau Bootstrap flow. | Farming content & storage |
| D-061 | River bait naming và rarity-tier progression | **Accepted từ yêu cầu — 2026-09-28** | Ba mồi production dùng display name tiếng Anh `Worm Bait` (Small), `Grain Bait` (Medium), `Spoon Lure` (Large); filename/`m_Name` của SO đổi tương ứng nhưng giữ nguyên GUID và stable `itemId` để không phá shop, Quick Bar hoặc save. `RequiredBaitTier` được cân lại theo rarity rank: rank 1–4 Small, rank 5–7 Medium, rank 8–10 Large. Luật permissive của D-059 giữ nguyên, nên mồi tier cao vẫn câu được toàn bộ tier thấp hơn. | Fishing content |
| D-062 | SaiGonMelon studio splash trước MainMenu | **Accepted từ yêu cầu — 2026-09-28; final startup behavior — 2026-09-28** | Player build bắt đầu ở `Bootstrap`, sau đó load additive scene `StudioIntro` và phát `Assets/Cinematics/StudioIntro/LogoSaigonMelon.mp4` toàn màn hình kèm audio. Audio clip đi qua `AudioSource` do `VideoPlayer` điều khiển và nhân theo `SettingsService.Current.SfxVolume`; background music bị suppress trong splash. Không nhận bất kỳ input skip nào. Khi callback video kết thúc, controller còn enforce tổng thời gian phát tối thiểu 8 giây bằng unscaled time rồi mới tự load `MainMenu` đúng một lần và unload `StudioIntro`; lỗi prepare/play fail-soft về `MainMenu` để không khóa startup. Không có màn logo tĩnh hay `Tap To Play`. `SceneFlowService` phải gọi one-shot suppression trước mọi Bootstrap reload nội bộ, nên New Game chỉ load `IntroCutscene`, Continue chỉ load `MapNhat`, Return chỉ load `MainMenu`; không đường nào phát lại studio splash. `IntroCutscene` Orynthals sau New Game giữ nguyên và là cinematic khác. | Studio startup presentation |
| D-063 | Inventory drag-to-discard (kéo item ra ngoài UI để hủy) | **Accepted từ yêu cầu — 2026-09-28; implemented and Play Mode tested — 2026-09-28; bounds + activation bug fixed — 2026-09-28; hotbar routing + typed quantity revised — 2026-09-29; event-order + HUD raycast fix — 2026-09-29** | Trong `InventoryWindowUI`, kéo một item slot ra ngoài bounds của cửa sổ Inventory (không phải chỉ thả vào khoảng trống giữa các slot bên trong cửa sổ) sẽ mở modal `InventoryDiscardConfirmUI` thay vì tự hủy ngay. Một drop target hợp lệ nằm ngoài cửa sổ (đặc biệt `QuickBarSlotUI` trong BottomHUD) phải gọi `InventorySlotUI.MarkDropHandled()` sau khi nhận item. Do Unity có thể gọi `OnEndDrag` trước `OnDrop`, `InventorySlotUI.OnEndDrag` còn raycast toàn bộ UI tại điểm thả và tự chặn discard nếu bất kỳ hit nào thuộc `QuickBarSlotUI`; không dựa riêng vào cờ callback. Frame trang trí của BottomHUD phải giữ `raycastTarget=false`, vì Frame nằm trên runtime quick-slot layer và nếu nhận raycast sẽ nuốt `OnDrop`; việc chặn Attack xuyên HUD thuộc `PlayerCombat` bounds check, không thuộc Frame. Stack có nhiều hơn một item mở thẳng trang Quantity, mặc định 1, xác nhận một lần để hủy đúng số lượng từ 1 đến số lượng hiện có. Item lẻ giữ popup xác nhận đơn giản. Hủy thực thi qua `InventoryManager.DiscardFromSlot(InventorySlot, int)` để tác động đúng slot reference đang kéo. Modal không push `GameState` mới, chỉ là overlay chặn raycast trên Inventory. UI dựng qua `Assets/Editor/InventoryDiscardConfirmPrefabBuilder.cs` → `Assets/Prefabs/UI/InventoryDiscardConfirm.prefab`; controller giữ migration runtime cho instance prefab +/- cũ để không làm hỏng scene/prefab override hiện có. `InventoryWindowUI.WindowRect` phải trỏ đúng `InventoryPanel`, và wrapper `InventoryDiscardConfirmUI` trong Bootstrap phải luôn active để singleton được khởi tạo; nội bộ `_root` mới là object bật/tắt popup. | Inventory item management UX |
| D-064 | Temporary MapNhat north exit gate to MapDuy | **Accepted từ yêu cầu — 2026-09-29; cập nhật return animation — 2026-09-29** | Lối đi phía bắc MapNhat author destination `MapDuy`. Trong lúc MapDuy chưa content-ready, trigger đặt ở mép trên con đường không load scene: Player chạm biên bị khóa input qua `GameState.Cutscene`, phát walk-down và di chuyển mượt về safe point tính động từ bounds collider (giữ X hiện tại, Y thấp hơn cạnh đáy 1 world-unit), sau đó mới mở modal `Comming Soon`. Cách tính động phải tiếp tục đúng khi designer chỉnh vị trí/offset/kích thước collider, không giữ fallback world coordinate cứng. Modal khóa gameplay qua `GameState.Dialogue`, đóng bằng OK/Escape/Enter/Space rồi trả về state trước; không ghi save, không gọi `SceneManager` và không tự sở hữu transition. Khi MapDuy hoàn tất phải nối gate qua `SceneFlowService` + stable spawn ID. | MapDuy content production |
| D-065 | Resource sheet integration và economy baseline | **Accepted từ yêu cầu — cập nhật 2026-09-29** | 24 dòng resource từ Google Sheet được ánh xạ vào data-driven content: 5 ore node rơi 2–3 ore, 16 material item mới cùng 3 item hiện có, 7 recipe refining tại `station.forge`. Merric (stable ID hiện hành `npc.town.artificer`) vừa bán vừa mua lại 14 ore/bar/leather/wood/coal và cung cấp cả 7 recipe refining; Hermetist giao dịch 5 gem. Khoảng giá ItemSO do project tự cân theo chuỗi nguyên liệu; buy range xấp xỉ gấp đôi sell range để ngăn arbitrage. Description tạm thời không author. Các node mới chỉ có definition, chưa đặt vào scene/prefab vì sheet không cung cấp world sprite; tool requirement giữ `None` vì hit path hiện chưa truyền equipped pickaxe. | Resource content production |
| D-066 | Quick Bar drag-to-clear và selection layering | **Accepted từ yêu cầu — 2026-09-28; cập nhật 2026-09-28** | Item đã gán có thể kéo ra ngoài toàn bộ 8 quick slot để xóa assignment mà không xóa item Inventory; kéo sang slot khác chuyển binding bằng stable `itemId`. Runtime overlay sao chép chính xác RectTransform của từng `QuickSlotBackground`; selection vàng phủ vừa khít background và toàn bộ runtime layer được chèn ngay dưới `Frame`, nên frame authored luôn render sắc nét phía trên. Save schema không đổi. | Quick Bar UX |
| D-068 | Pixellab character asset generation pipeline | **Accepted từ yêu cầu — 2026-09-29; phạm vi thu hẹp — 2026-09-30** | Mọi animation state mới cho Player (Fishing, Farming...) gen bằng Pixellab phải theo quy trình composite-trước-tách-part-sau đã document tại `PixellabCharacterAssetPipeline.md`: canvas tuyệt đối giống nhau giữa Head/Body/Weapon/Shadow của cùng state, số frame/hướng nhất quán giữa các part, AttackFX tiếp tục là `SpriteLibraryAsset` riêng (`AttackFXLib.spriteLib`) không gộp vào Head/Body/Weapon và không có FX mặc định dùng chung giữa các state tấn công. Naming file/category mới bám đúng convention `<Part>_<State>`/`Frame_N` đã dùng cho Swordsman lvl1-9. **Cập nhật 2026-09-30**: nhánh gen animation nhân vật (Fishing/Farming) bằng pipeline này đã **dừng** sau nhiều vòng thử nghiệm cho thấy chi phí sửa lỗi tách layer quá cao so với lợi ích (xem `PixellabCharacterAssetPipeline.md` §các bản cập nhật và `SkillVfxPipeline.md` §5). **Skill VFX không còn thuộc phạm vi quyết định này** — dùng kiến trúc riêng, đơn giản hơn nhiều (object độc lập, không tách layer), xem D-069/`SkillVfxPipeline.md`. | Character content production (Fishing/Farming, tạm dừng) |
| D-069 | Skill VFX architecture — layer `SkillFX` riêng, ẩn Weapon lúc cast, tái dùng animation tấn công có sẵn | **Accepted từ yêu cầu — 2026-09-30** | Skill (projectile + một số skill định hướng) **không cần animation nhân vật mới** — lúc cast dùng lại nguyên `IdleAttack`/`WalkAttack`/`RunAttack` đã có. Thêm GameObject `SkillFX` (sibling `Head`/`Body`/`Weapon`/`AttackFX`) + `PlayerSkillFX.cs` (partial class mới): `BeginSkillCast()` ẩn `Weapon`, `EndSkillCast()` hiện lại **đúng theo trạng thái trang bị thật** (`EquipmentManager.GetEquipped(EquipSlot.Weapon)`), không tự bật nếu người chơi vốn không cầm vũ khí. Đã verify Play Mode thật trong `DemoScene` (trang bị qua đúng API `Equip()` — không phải nút test `EquipSwordByIndex` vốn không cập nhật `GetEquipped()`): chu trình hiện→ẩn→hiện đúng cả 2 trường hợp có/không vũ khí. Xác nhận `AttackFX` (đòn đánh thường) không phụ thuộc trạng thái `Weapon.enabled`, nên ẩn Weapon lúc cast skill không ảnh hưởng AttackFX. VFX skill gen bằng Pixellab như **object độc lập** (`create_1_direction_object`/`create_8_direction_object` + `animate_object`), không qua pipeline composite-nhân-vật của D-068 — không cần tách layer. Test trong `DemoScene` trước, chưa đưa sang `MapNhat` (theo `DemoSceneWorkflow.md`). Chi tiết đầy đủ: `SkillVfxPipeline.md`. | Skill/VFX content production |
| D-067 | Equipment sheet integration, level gates và tier economy | **Accepted từ yêu cầu — cập nhật 2026-09-29** | 55 Equipment Items từ Google Sheet `gid=0` giữ stable itemId/GUID hiện hành, nhận tên, mô tả, level requirement, stat tăng đơn điệu theo tier, price range suy ra từ giá nguyên liệu và recipe upgrade data-driven. Merric/Artificer cung cấp Sword/Body/Foot/Head/Shield; Agnes/Hermetist mua-bán 5 gem và cung cấp Ring/Necklace. `EquipmentItemSO.requiredLevel` là nguồn duy nhất cho cả equip gate và craft gate; craft thiếu level thất bại trước khi tiêu nguyên liệu. Recipe asset được phân thư mục theo tên NPC nhưng giữ nguyên `.meta`/GUID. Metal/diamond dùng Bar; typo `Clockmaker` tại `head_lvl5` được hiểu là previous-tier `Copper Helm`; `ring_lvl4` dùng Wood Log. Năm SO sheet yêu cầu bỏ (`shield_lvl9`, `ring_lvl9-10`, `necklace_lvl9-10`) bị xóa khỏi asset/catalog; save cũ chứa ID retired dùng fail-soft resolver, không tự đổi thành item khác. | Equipment content production |

| D-070 | Skill VFX — rescope 3 nguyên tố khớp Boss (Thủy/Địa/Phong), bỏ Hỏa, làm Thủy trước | **Accepted từ yêu cầu — 2026-09-30; cập nhật bỏ Hỏa — 2026-09-30** | Thay vì lần lượt làm 7 nguyên tố kiểu Genshin, phạm vi production của Skill VFX (D-069) thu hẹp lại đúng **3 nguyên tố khớp 3 Slime Boss** sẽ làm: Thủy (Hydro), Địa/Nham (Geo), Phong (Anemo). Mỗi nguyên tố dùng chung khung 6 "skill-shape" element-agnostic (Projectile định hướng, Vòng tròn mục tiêu, Quạt/Nón định hướng, Tia liên tục, Hào quang tự thân, Vật triệu hồi đứng yên) — nguyên tố chỉ đổi VFX/tên/damage-type, không đổi cơ chế code. **Cập nhật 2026-09-30:** bộ Hỏa (Pyro, 4 skill Cầu Lửa/Mưa Thiên Thạch Lửa/Phun Lửa/Thiêu Đốt) từng dùng làm ví dụ xác nhận khung 6 khuôn đã **bỏ hoàn toàn theo yêu cầu** — không còn giữ làm tham khảo trong `SkillVfxPipeline.md`. **Thứ tự production: Thủy làm trước** (pilot, xác nhận trọn quy trình gen Pixellab + tích hợp `SkillFX`/`SpriteLibrary` trước khi lặp lại cho Địa rồi Phong). Mỗi nguyên tố Thủy/Địa/Phong dùng đúng 4 khuôn (Projectile/Vòng tròn/Quạt/Hào quang) — danh sách skill cụ thể từng nguyên tố xem `SkillVfxPipeline.md` §7.3. **Đề xuất tam giác khắc chế 1 chiều — CHƯA Accepted, chỉ ghi nhận ý tưởng**: Phong khắc Thủy, Thủy khắc Địa/Nham, Địa/Nham khắc Phong (mỗi Boss chỉ bị khắc chế đúng 1 nguyên tố); cơ chế damage-type/elemental-status trong code chưa thiết kế, cần xác nhận riêng trước khi đụng code combat. Chưa gen VFX Pixellab nào. Chi tiết đầy đủ: `SkillVfxPipeline.md` §7. | Skill/VFX content production |

| D-071 | Skill Projectile VFX — đổi từ 8 hướng bake sẵn sang 1 hướng + xoay Transform runtime | **Accepted từ yêu cầu — 2026-09-30** | Override phần "Projectile VFX" của quyết định gốc trong `SkillVfxPipeline.md` §8 (8 hướng bake qua `create_8_direction_object`, không xoay `Transform` vì sợ vỡ pixel-art). Sau khi đối chiếu asset mẫu thương mại thật (`craftpix-781160-10-magic-effects-pixel-art-pack/PNG/water`, 11 frame) xác nhận: VFX dạng blob/giọt nước không có chi tiết bất đối xứng mạnh (không tay/chân) xoay `Transform` không vỡ hình, và đây chính là cách asset thật dùng. Đổi sang: gen đúng **1 hướng** qua `create_1_direction_object` (mũi sprite hướng +X), `SkillProjectile.cs` xoay `Transform.rotation` theo đúng góc aim thật khi `Launch()` — không snap 8 hướng nữa. Áp dụng cho mọi skill dùng khuôn "Projectile định hướng" và "Quạt định hướng" (§7.1) ở cả 3 nguyên tố, không chỉ Thủy. Đồng thời xác nhận asset mẫu là **1 sequence đầy đủ vòng đời** (spawn nhỏ → bay lớn dần có đuôi → nổ tia nước → tan biến), không phải 1 pose lặp — phần **Travel** (bay) đã gen và tích hợp cho Giọt Nước Xoáy (object `730f5ea6-a00e-4192-bbce-5f3270e8a767`, prefab `WaterProjectile_GiotNuocXoay.prefab`, verify Play Mode PASS); phần **Cast/Spawn** và **Impact/Burst+Fade** là VFX one-shot riêng, chưa gen, không chặn việc dùng thử skill hiện tại. Chi tiết đầy đủ: `SkillVfxPipeline.md` §8.2-8.3. | Skill/VFX content production |

| D-072 | Thủy Skill VFX — chốt công thức art style "turbulent water" + quy trình animation chống giật/seam | **Accepted từ yêu cầu — 2026-10-02** | Sau nhiều vòng lặp (vòng phép thuật/pinwheel/bullseye đồng tâm bị nhận nhầm là spinner/portal; ripple mỏng đồng tâm mượt lệch chunky style; `image_to_pixelart` cho kết quả lốm đốm không dùng được), chốt công thức prompt chuẩn bắt buộc cho mọi VFX Thủy: hard-edged chunky cel-shade 4 tông (navy/mid blue/cyan/white-cyan), mép nước phải **răng cưa lồi lõm + bọt trắng** (không viền tròn trơn), hiệu ứng lốc xoáy phải có **lỗ tối ở tâm** (không phát sáng — tránh đọc nhầm thành cổng dịch chuyển). Đồng thời chốt quy tắc animation: không ép tổng frame dài bằng cách lặp/kéo dài 1 đoạn ngắn (gây giật), ưu tiên kỹ thuật reverse-frame (`reversed(frames[1:]) + frames`) để có rise-hold-fall từ 1 lần gen duy nhất thay vì ghép nhiều object khác nhau (gây "seam" lệch style tại điểm nối). Chốt luôn 2 vấn đề kỹ thuật phát sinh khi tích hợp Skill 2 (vùng hiệu ứng tại chỗ, không phải projectile bay): VFX mặt đất phải cùng Sorting Layer `Default` với Enemy (không phải `Player`) và cần `sortingOrder` thấp hẳn (vd -100) để không bị hoà thứ tự Y-sort khi tâm hiệu ứng trùng chính xác toạ độ Y của entity khác; input ảnh base64 cho Pixellab bị MCP client cắt cụt ở ~1200-1225 ký tự nên ảnh tham khảo phải resize nhỏ + quantize màu trước khi encode. Đã áp dụng ngược lại cho Skill 1 (re-gen `GiotNuocXoay_Fly_v2.png`/`GiotNuocXoay_Impact_v2.png` đồng bộ style) và Skill 2 (`VongXoayNuoc_Idle_v3.png`). Chi tiết đầy đủ + bảng asset tham khảo: `ThuySkillVfxArtStyleGuide.md`. | Skill/VFX content production |

| D-073 | Skill 3 Thủy — đổi khuôn từ Quạt định hướng sang Tia liên tục (laser nước, tự duy trì, root) | **Accepted từ yêu cầu — 2026-10-02** | Override bảng khuôn-skill của D-070 chỉ cho Thủy: Skill 3 không còn là "Đợt Sóng" (Quạt định hướng #3, không ngắm) mà đổi thành **"Tia Nước Xoáy"** dùng khuôn **Tia liên tục #4** (§7.1) — có ngắm hướng thẳng, tái dùng cơ chế aim của Skill 1 (`Player.BeginAimSkill`/`PlayerSkillCast.cs`). Khác với mô tả gốc "giữ nút duy trì" của khuôn #4: skill này **tự động duy trì ~2-3 giây sau khi xác nhận hướng**, không cần giữ input. Không gây knockback — thay vào đó **root/đứng yên tại chỗ** mọi enemy đang dính tia trong lúc còn nằm trong vùng tia, tái dùng `ISlowable.ApplySlow(0f, duration)` đã có (hệ quả D-072), không cần interface mới. Gây sát thương theo tick liên tục (mẫu tham khảo: `SkillGroundImpact.cs`). VFX dải nước kéo dài bằng `SpriteRenderer.drawMode = Tiled` thay vì stretch méo hình, vẫn gen canvas vuông 176×176 theo đúng pipeline. Chỉ đổi cho Thủy — Địa/Phong giữ nguyên Quạt định hướng ở Skill 3 cho tới khi có yêu cầu khác. Chi tiết đầy đủ: `SkillVfxPipeline.md` §7.6. | Skill/VFX content production |

| D-074 | Skill 4 Thủy — đổi khuôn từ Hào quang tự thân sang Quạt định hướng, trở thành ultimate | **Accepted từ yêu cầu — 2026-10-02** | Override bảng khuôn-skill của D-070 chỉ cho Thủy: Skill 4 không còn là "Lá Chắn Thủy Triều" (Hào quang tự thân #5, buff tạm thời không gây sát thương) mà đổi thành **"Sóng Thần Tam Trùng"** dùng khuôn **Quạt định hướng #3** (§7.1, không ngắm, theo `FacingDirection`) và trở thành **skill mạnh nhất, vai trò ultimate** của bộ Thủy. Cơ chế: **3 đợt sóng thần liên tiếp** quét vùng quạt phía trước, phát cách nhau 1 khoảng delay ngắn (số liệu thời gian delay/cooldown chưa chốt — để test cảm giác thật trong DemoScene trước khi final). VFX quy mô lớn hơn rõ rệt Skill 1-3, đúng công thức `ThuySkillVfxArtStyleGuide.md`. Hệ quả: bộ Thủy không còn minh hoạ đủ cả 4 khuôn gốc của D-070 (thiếu Hào quang tự thân) — chấp nhận, vì Địa/Phong vẫn giữ đủ 4 khuôn làm template khi tới lượt. Chỉ đổi cho Thủy — Địa/Phong giữ nguyên Hào quang tự thân ở Skill 4 cho tới khi có yêu cầu khác. **Cập nhật 2026-10-02:** sóng ngắm tự do bằng chuột (không dùng `FacingDirection`), mỗi đợt lao tới và nở rộng dần theo quạt (góc chốt lại 50°)/tầm ~7, gây sát thương + đẩy lùi theo hướng từ tâm quạt ra, mỗi enemy 1 hit/đợt. **Cập nhật 2026-10-02 (AoE):** sóng là AoE xuyên enemy — trúng MỌI enemy quét qua (dedupe theo component `IDamageable`, không theo `transform.root`); enemy KHÔNG chặn sóng, chỉ collider rắn không phải `IDamageable` (tường, cây, pickup) ở dải giữa mới chặn (điều chỉnh lại quyết định "bị chặn bởi mọi vật có collider" cho riêng enemy). Skill 2 áp dụng cùng cách dedupe. Chi tiết đầy đủ: `SkillVfxPipeline.md` §7.7. | Skill/VFX content production |
| D-075 | Địa/Nham Skill VFX — style guide riêng kế thừa D-072 (chunky cel-shade, bảng màu nâu đất/be, đá góc cạnh + mảnh vỡ); Skill 1 Thạch Trụ làm đầu tiên (2026-10-02). Đề xuất đổi khuôn S3 → Tường Đá, S4 → Địa Chấn (ultimate) chờ làm tới lượt mới cập nhật §7.3 | **Accepted từ yêu cầu** | Xem `GeoSkillVfxArtStyleGuide.md`; harness test chuyển nguyên tố bằng Tab | Skill/VFX content production |
| D-076 | Skill 2 Địa/Nham — đổi từ Gai Đá sang Đấu Trường Đá: vành cột đá nhốt địch (collider vòng riêng layer `SkillWall`), làm chậm + giảm phòng thủ (`IVulnerable`, hook combo), gai đá bên trong gây choáng (`IStunnable`) + icon sao xoay trên đầu. Thêm interface `IStunnable`/`IVulnerable` cho enemy (2026-10-02) | **Accepted từ yêu cầu** | Hệ số giảm phòng thủ x1.3 và thời gian choáng 1.5s là giá trị khởi đầu, chỉnh khi thiết kế combo; chi tiết `SkillVfxPipeline.md` §7.8 | Skill/VFX content production |
| D-077 | Skill 3 Địa/Nham — "Mảnh Đá Văng" đổi thành Bãi Gai Đá: gai đá mọc lan về phía trước phủ kín hình nón (AoE, damage + choáng 1.2s + giữ chân 2s bằng vòng gai nhỏ quanh chân enemy có trước/sau theo Y-sort, bị vật cản chặn). Giữ khuôn Quạt định hướng (2026-10-02) | **Accepted từ yêu cầu** | Tái dùng asset gai Skill 2 + burst Skill 1; chi tiết `SkillVfxPipeline.md` §7.9 | Skill/VFX content production |
| D-078 | Skill 4 Địa/Nham — đổi từ "Da Đá" (buff phòng thủ) sang ultimate Thiên Thạch Giáng Thế: mưa thiên thạch trong vòng tròn mục tiêu, 4 giai đoạn hiệu ứng (tụ lực, cảnh báo, mưa + thiên thạch cuối, dư chấn); đầu tư hiệu ứng nhiều hơn các skill khác (2026-10-02) | **Accepted từ yêu cầu** | Hiệu ứng thêm (vỡ mảnh, gai quanh hố, chớp cam/hit-stop, combo Skill 2...) chờ user chọn; chi tiết `SkillVfxPipeline.md` §7.10 | Skill/VFX content production |
| D-079 | Skill 4 Thủy — nâng cấp thành ultimate bằng hiệu ứng cast/kết (tụ lực, gợn sóng cảnh báo, phun nước + vệt ướt mỗi đợt, rồng nước đợt 3, trạng thái ướt, nổ nước + vùng ngập + mưa rào) bọc ngoài 3 đợt sóng D-074; kích thước/sát thương sóng giữ nguyên (2026-10-03). Quy tắc: mọi hiệu ứng skill phải là animation Pixellab | **Accepted từ yêu cầu** | Chi tiết `SkillVfxPipeline.md` §7.7.1; tái dùng `SkillScreenFX` (D-078) | Skill/VFX content production |
| D-080 | Bộ Phong (Wind) — chốt ý tưởng 4 skill (2026-10-03): S1 Đao Phong boomerang, S2 Cuồng Phong hất tung enemy, S3 Trận Gió quạt hẹp 3 nhịp + đập tường, S4 Đại Bàng Gió ultimate (đổi từ "Cuồng Phong Bao Bọc" buff). Thêm cơ chế `IAirborne` (bay lên) và "đập tường" | **Accepted từ yêu cầu** | Chi tiết `SkillVfxPipeline.md` §7.11; style guide `WindSkillVfxArtStyleGuide.md`; làm lần lượt S1→S4 | Skill/VFX content production |
| D-081 | Gen asset Pixellab — LUÔN dùng `create_image_pixen` (1 gen) + `animate_image` (4 gen cho 176px × 8 frame) thay cho `create_1_direction_object` (20 gen) + `animate_object`; không dùng Pro. Mục đích tiết kiệm generation (2026-10-03) | **Accepted từ yêu cầu** | Quy trình bắt buộc ghi ở `SkillVfxPipeline.md` §4 và `WindSkillVfxArtStyleGuide.md` mục 5; ngoại lệ phải ghi lý do | Skill/VFX content production |
| D-082 | SFX combat Player + bộ skill Thủy/Địa/Phong — làm **DemoScene trước**, port sang Scene khác chỉ sau khi user chốt (2026-10-03). Đề xuất mở rộng `SoundFXManager` (pool AudioSource, pitch jitter, cooldown/voice limit, `PlaySfxAt`, loop handle) giữ nguyên API cũ | **Superseded bởi D-103** (2026-10-04): hạ tầng đã được triển khai; Claude thay Codex | Kế hoạch ở `CombatSkillSfxPlan.md`; không tải file Freesound khi chưa được phép | Audio / Skill production |
| D-083 | Map Boss riêng cho 3 hệ Thủy/Địa/Phong — mỗi hệ 1 scene arena đơn giản, góc nhìn top-down 3/4 như tham chiếu Titan Souls, camera cố định, ngách trụ triệu hồi giữa-trên, 3 không gian KHÁC NHAU (Địa: đấu trường đá kín chữ nhật; Thủy: đảo tròn giữa hồ; Phong: đài trời lơ lửng nham nhở) chỉ chung hợp đồng kỹ thuật (spawn/bounds/camera/shrine anchor/exit); art Pixen mật độ skill PPU 48 thay tileset 16px; **map lớn (interior Địa 138×75 (sàn đi được trong ảnh: ×2 ngang ×1.5 dọc so với 46×33, rồi thêm ×1.5 cả hai chiều; user kiểm tra bằng ảnh); camera follow có Confiner), nền trống gen trước rồi object gen riêng, mọi map có chuyển động môi trường (user 2026-10-03); decor chỉ ở viền/góc/tường vì boss di chuyển khắp sân (BossArenaMapDesign §3C); art nền = 1 ảnh Pixen gần vuông + nới rộng bằng lặp/lật; object vẽ ở mật độ pixel của nền; tượng triệu hồi đặt GIỮA sân, biến mất khi kích hoạt rồi boss từ từ hiện ra; hiệu ứng môi trường (cát bay ngang màn hình, cỏ khô lăn) là trọng tâm; concept boss Earth = golem đá lơ lửng (ứng viên 1203)** (2026-10-03). Luồng dài hạn: trụ teleport (DemoScene) → UI chọn map → arena → trụ triệu hồi + UI Shrine + ngọc → spawn boss (**phần sau chưa thiết kế**). Concept boss mới: cua (Thủy), golem đá (Địa), cú thần (Phong) | **Accepted từ yêu cầu — 2026-10-03** Đã chốt: concept boss mới (cua/golem/cú) THAY Slime Boss ở D-070; nền map gen tileset mới bằng Pixellab (16px); sân interior 34×20 đủ rộng để đánh/cast/né; dựng Earth trước; trụ teleport gen riêng; **arena vẫn mở sau khi hạ boss để đánh lại, về sau có thể tăng độ khó, mục đích farm item** (tracker chỉ ghi cờ hạ lần đầu, không chặn spawn; mở rộng save phải ghi tài liệu trước) | Thiết kế ở `BossArenaMapDesign.md`; hiện KHÔNG có tileset/map nào trên Pixellab → ưu tiên dựng bằng gói tileset có sẵn, Pixellab chỉ gen prop đặc thù (Pixen, D-081); cần xác nhận concept mới thay "Slime Boss" ở D-070 và chính sách đánh lại boss (ảnh hưởng save) | Boss / World content |
| D-084 | Ý tưởng 3 Boss (2026-10-03): mỗi boss một môi trường và bộ 5 skill khác nhau — Địa (Thạch Nhân, sân kín, telegraph/vùng), Thủy (Cua, đảo + thủy triều, địa hình đổi), Phong (Cú, đài trời + gió/mép vực, pha bay/đáp). Khung chung: Phase theo % máu → Đợt (Combo → Recovery); telegraph thống nhất; `BossController` + `BossDefinitionSO` mới thay vì sửa `EnemyUniversal`. Boss Địa: sprite `EarthGolem_Final_256` đã chốt | **Proposed — chờ user duyệt** (`BossEncounterConcepts.md` §8) | Ràng buộc từ code: player đi 2/chạy 4 đơn vị/s, KHÔNG có lướt né; sát thương/HP boss để SO (user: config sau); khắc chế nguyên tố +25% cần chấp nhận riêng (D-070 mới là đề xuất); ngân sách Pixellab còn 295 gen nên animation boss dùng phương án tách lớp (~50 gen/boss) | Boss / Combat content
| D-085 | Player Dash (2026-10-03, yêu cầu user, DemoScene trước): phím Space/gamepad South, lướt ~3.2 đơn vị trong 0.2 s, hồi 0.8 s, tốn 20 stamina, miễn sát thương 0.12 s đầu, có bóng mờ; animation = frame ĐẦU + frame CUỐI của clip Run 4 hướng (`DashDown/Left/Right/Up`, sinh bằng `Tools > Project Game > Player > Build Dash Animations`) nên dùng được cho mọi SpriteLibrary level 1–9 | **Accepted từ yêu cầu — 2026-10-03** | **Đã kiểm chứng (2026-10-03):** 144/144 kiểm tra sprite (Body+Head × level 1–9 × 4 hướng × frame đầu/cuối) ra đúng `Run_*_0`/`Run_*_7`; Play Mode: vận tốc 16 đơn vị/s, i-frame 0.12 s, clip DashDown, 4 bóng mờ, trừ 20 stamina; EditMode `PlayerStaminaTests` 4/4. Lưu ý Player nằm trong DontDestroyOnLoad và scene active là Bootstrap nên điều kiện scene là "scene trong danh sách đang được nạp". `PlayerDash.cs` (partial `Player`), field `_dashScenes = {DemoScene}` giới hạn scene (thêm scene khác sau khi user chốt); hệ quả: giả định "player không có dash" trong `BossEncounterConcepts.md` §0 không còn đúng ở DemoScene — telegraph/thời gian boss cần cân lại khi làm boss | Player / Combat |
| D-086 | Combat Boss Earth thiết kế lại có Dash (2026-10-03): 5 skill (Thiết Quyền Nghiền, Mưa Đá Vỡ, Địa Mạch Gai, Phi Quyền, Cộng Hưởng Lõi), 3 phase theo máu (100/65/30%), đợt = Combo → Recovery (boss nhận ×1.25/×1.5), telegraph có phase, i-frame dash dùng sẵn qua `Player.TakeDamage`; `BossController` + `BossDefinition` (ScriptableObject) thay vì mở rộng `EnemyUniversal` | **Accepted từ yêu cầu — 2026-10-03** (thay phần Địa của D-084; Thủy/Phong chưa) | `EarthBossCombatPlan.md` §6B: đã kiểm chứng Play Mode + EditMode; test spawn trong DemoScene (F6/F7); chưa có animation tư thế, Shrine, thưởng 'né sát', cân bằng; HP 2400, B=14 là giá trị khởi điểm trong SO | Boss / Combat |
| D-087 | Scene `BossArena_Earth` (2026-10-03): dựng từ bản sao MapNhat; nền 1320×804 PPU 9 (sàn ≈ 141×71), tượng triệu hồi giữa sân tan biến → boss hiện dần → chết → tượng trở lại (đánh lại được); decor chỉ ở viền; thời tiết cát (mảng cát, cỏ lăn, hạt cát); camera ortho 11 + confiner; spawn `arena_entry/boss_spawn/shrine_anchor` | **Accepted từ yêu cầu — 2026-10-03** | `BossArenaMapDesign.md` §10: đã kiểm chứng Play Mode; chưa có teleport/Shrine UI/minimap riêng/tiếng bước chân; save ở arena cần quyết định riêng; `BossDefeatTracker` chưa nối | Boss / World |
| D-088 | Cân lại kích thước boss arena (2026-10-03) theo thực hành game chuyên nghiệp: player ≈ 6% chiều cao màn hình, boss ≈ 23% (6 đơn vị), sân ≈ 1.5× khung nhìn (63.6×31.7, PPU 20), camera ortho 12 bám điểm giữa player↔boss và tự lùi tới 15.5, mũi tên chỉ boss ngoài màn hình, skill bị cắt theo biên sân | **Accepted từ yêu cầu — 2026-10-03** (thay các kích thước 46×38 / 92×50 / 138×75 ở D-083/D-087) | `BossArenaMapDesign.md` §11: đã đo trong Play Mode; thêm tham chiếu `Unity.Cinemachine` vào `ProjectGame2D.Runtime.asmdef` cho `BossCameraDirector` | Boss / Camera |
| D-089 | Trụ teleport + UI chọn map trong DemoScene (2026-10-03): click trụ → UI 3 thẻ boss (Earth sẵn sàng, Water/Wind "coming soon") → `SceneTravel` chuyển sang `BossArena_Earth` bằng `SceneFlowService`, giữ level/kinh nghiệm/máu qua bản chụp trong bộ nhớ; trụ trở về trong arena (khóa khi đánh boss). **Chỉ phiên Development (không save) được du hành** — phiên có save bị từ chối cho tới khi có quyết định về save/du hành | **Accepted từ yêu cầu — 2026-10-03** (phần phiên có save: chưa quyết định) | `BossArenaMapDesign.md` §12; đã kiểm chứng Play Mode hai chiều; click chuột thật chưa tự kiểm chứng; map Water/Wind chưa có scene | World / Boss |
| D-090 | Shrine UI bỏ ngọc triệu hồi boss (2026-10-03): click tượng triệu hồi trong `BossArena_Earth` → `BossShrineUI` (ô socket = số ngọc yêu cầu, nút PLACE ORB / TAKE BACK / AWAKEN / CANCEL, Esc đóng). Vật phẩm `item.material.orb_earth` (Earth Orb, Material, stack 99); `BossArenaController` có `_summonItem` + `_summonItemCount` (mặc định 1, cấu hình được). Ngọc chỉ rời túi khi bấm AWAKEN; `TrySummonWithOffering()` trừ đúng số lượng rồi gọi `TrySummon()`, thất bại thì hoàn trả. Chỉ mở khi `State == StatueIdle`. Build bởi `BossShrineBuilder` (menu Tools/Project Game/Boss/Shrine - Build; `BossArenaEarthBuilder` tự gọi lại). **Mở:** cách người chơi kiếm Earth Orb (chưa có loot; test bằng DevPanel spawn id), du hành trong phiên có SaveData. |
| D-091 | Nghi lễ triệu hồi: 4 tượng gác bắn laser (2026-10-03): 4 `GuardianStatue` ở góc `BossArena_Earth` được xoay về phía tượng triệu hồi (2 sprite Pixen mới `Objects/Guardian/GuardianStatue_FaceSE/FaceNE`, phía đông lật `flipX`; góc bắc nhìn xuống, góc nam nhìn lên), collider phủ cả bệ (sửa lỗi player đứng được lên tượng). Khi AWAKEN: camera zoom ra (`BossCameraDirector.BeginRitual`, size 18.5) → mắt tượng tích năng 1.2 s → 4 tia laser giật (`SummonRitualFX`, thủ tục, không cần art) bắn vào tượng triệu hồi 1.8 s, rung màn hình tăng dần → nổ (flash + tia lửa + animation vỡ có sẵn) → bụi → boss hiện. Cấu hình trên `BossArenaController` (`_ritualEmitters`, thời gian, `_ritualCameraSize`); build bởi `BossRitualBuilder` (menu Tools/Project Game/Boss/Ritual - Build, `BossArenaEarthBuilder` tự gọi). **Giới hạn:** tượng gác tĩnh (không có animation quay đầu); hai tượng phía bắc nằm sát mép trên nên chùm tia đi sau HUD khi zoom tối đa. |
| D-092 | Animation boss Earth = phương án A (2026-10-03; user ban đầu chọn B rồi đổi sang A): 8 clip 256×256 × 8 frame bằng Pixellab `animate_image` từ sprite gốc (Idle, Move, Slam, Raise, Stomp, Fist, Resonance, Recovery; ≈ 95 gen) + `BossClipPlayer` phát clip theo skill với điểm giữ. Rủi ro đã báo user: còn 286 gen đến 27/10 nên Water/Wind khó đủ ngân sách cùng phương án A (đề xuất B cắt lớp miễn phí cho hai boss đó). Gameplay/số liệu không đổi. Chi tiết `BossAnimationPlan.md`. |
| D-093 | Bộ skill nguyên tố + dash của player trong `BossArena_Earth` (2026-10-03): copy `SkillTestHarness_DEBUG` từ DemoScene sang arena (Tab đổi Water/Earth/Wind, Q/E/R/T; trỏ về Player của arena) và thêm `BossArena_Earth` vào `Player._dashScenes`. Vẫn là bộ test tạm (chưa có mana/cooldown/hệ thống skill thật) — khi skill được tích hợp chính thức thì gỡ harness khỏi arena. Build bởi `BossArenaKitBuilder` (menu Tools/Project Game/Boss/Arena Earth - Add Player Skill Kits); **chạy lại sau mỗi lần `Arena Earth - 2 Build Scene`**. |
| D-094 | Skill của player trúng được boss + tia nước hiện trong arena (2026-10-03): (1) `SkillBeam` bỏ qua collider trigger không-damageable đang bao quanh điểm bắn (vùng giới hạn camera `BorderMap` của arena, vùng tutorial/quest) — trước đó tia bị cắt còn độ dài ~0 nên không thấy; (2) hurtbox boss có thêm collider đặc `excludeLayers = ~0` (giữ collider trigger cho projectile/đánh thường) vì mọi skill kiểu overlap đều bỏ qua trigger nên sẽ không trúng boss; collider đặc không đẩy player. Đã kiểm chứng: tia dài đủ 6 đơn vị, overlap đặc tìm thấy boss và trừ máu, player không bị đẩy. Chưa tự test từng skill trúng boss. |
| D-095 | Đổi tuyệt kỹ Cộng Hưởng Lõi của boss Earth (2026-10-03, user yêu cầu): từ vòng sóng mở rộng có khe 40° (user: "không né được") sang **đạn đá bắn toả 360°** theo đợt — 4/5/6 đợt × 20/24/28 viên đều nhau, tốc độ 8, 0.8 B/viên, mỗi đợt lệch nửa bước để đổi làn, nan hoa đỏ báo 0.5 s. Số liệu nằm trong `BossDefinition` (`resonanceBurst*`, cấu hình được); code vòng sóng cũ giữ lại không dùng. Sửa D-086 §4 skill 5. |
| D-096 | Nắm đấm Phi Quyền = sprite nắm đấm đá + giảm kích thước đá (2026-10-03, user yêu cầu): asset `Resources/VFX/Skills/Earth/RockFist_Fly.png` (9 frame 96×64, PPU 32, mũi nắm đấm hướng +X) gen bằng Pixen + `animate_image` (2 gen theo D-081; seed 903), scale **1.4** (≈4.2 đơn vị; thử 0.9 ≈ 2.7 thì user thấy nhỏ; cục đá cũ scale 2.4 ≈ 5 đơn vị); không có sprite thì quay về cục đá cũ (scale 1.2). Đạn đá của Cộng Hưởng Lõi giảm scale 1.3 → 0.6 (đường kính ≈ 1.3, gần vùng trúng). Import qua menu Tools/Project Game/Boss/Import Rocket Fist Sprite (`BossClipSetup`). |
| D-097 | Map boss Water = **Bãi Biển Triều Cường**, nền bản A (2026-10-03, user chọn): thay "Đảo Hồ Thần" của D-083; sân đi được bằng Earth (nền 1320×804, cùng tỉ lệ thế giới ⇒ ≈ 63.6×31.7 đơn vị). Quy trình: Pixen 512×424 (seed 21, 3 gen cho 3 ứng viên A/B/C) → `Tools/arena_extend_beach.py` nới lên 1320×804 không phóng pixel (bờ biển: lật đối xứng tại đỉnh/đáy sóng ⇒ vịnh lượn mượn kink; cát: lặp + đường nối tối ưu; hai viền cồn: lật dọc; xoá chấm lặp rồi rải lại đá/vệt cát). Mặc định tạm cho các câu còn mở (chờ user xác nhận): tượng = ốc tù và, 4 totem san hô, cua chui lên từ cát giữa bãi, triều ảnh hưởng gameplay (nước nông chậm 40%, cua nhanh ×2). Tiếp theo: duyệt map → gen boss cua → duyệt boss → thiết kế skill → duyệt. |
| D-098 | Animation sóng biển cho map Water (2026-10-03, user yêu cầu): ô sóng 200×236 (nửa chu kỳ sóng của nền) gen bằng `animate_image` với **khung cuối ghim = khung đầu** để khép vòng (8 gen/6 gen mỗi lần; lần 1 không ghim bị trôi một chiều và bỏ), `Tools/arena_sea_animate.py` ép màu về bảng màu nền, chỉ cho biển/bọt/cát ướt chuyển động (cát đứng yên), mờ mép ô, lật xen kẽ và lệch pha 5 đoạn của dải biển. Tài sản: `Anim/SeaWave_Tile_8f.png` (8 frame), preview `Anim/WaterMap_Anim_Preview.gif`. Đoạn đuôi bờ phải (x 1084–1267, hình bờ khác các đoạn lật) dùng lại ô lật nhưng kéo lệch từng cột theo đường bờ thật (0 gen thêm); dải 35 px ngoài cùng bên trái vẫn tĩnh. Triều dâng/rút bằng code làm sau khi dựng scene arena. Chi phí 12 gen. |
| D-099 | Boss Water = **Cua Giáp Thủy Triều, bản D** (2026-10-03, user chọn trong 4 ứng viên Pixen 256×256 seed 101/202/303/404; 4 gen) và animation **cắt lớp miễn phí** (D-092 §6 phương án dự phòng cho Water/Wind): `pixelart_workbench draw` tách râu ×2, đầu, hai càng (polygon bám hình càng, khớp quay riêng), hai nhóm chân, thân; canvas 320×320 (sprite offset 32,32, tâm giữ nguyên); 4 clip 9 frame: `Crab_Idle`, `Crab_Move` (đi ngang), `Crab_Snap` (dang hai càng → kẹp, giữ ở frame 4), `Crab_Recovery` (gục, giữ ở frame 6). Công cụ: `Tools/crab_recipe.py` (sinh recipe), `Tools/fetch_crab_clips.py` (tải + dọn mảnh thừa + ghép strip). Skill của cua **chưa thiết kế**: chờ user duyệt boss, rồi mới thiết kế skill → duyệt (đúng thứ tự user yêu cầu); các clip cho skill (Lặn, Sóng, Bong bóng, Xoáy) sẽ dựng sau khi chốt skill. |
| D-100 | Idle/Move của cua bằng `animate_image` thay cắt lớp (2026-10-03, user yêu cầu sau khi thấy chân bị lát/hở ở clip cắt lớp): ảnh tĩnh công khai từ workbench làm `first_frame_url`; lần 1 (8+8 gen) trôi một chiều + râu biến dạng thành vòng ⇒ bỏ; lần 2 ghim `last_frame_url` = khung đầu và dặn giữ hình râu (8+8 gen) khép vòng được (khung cuối ≈ khung đầu, ~300 px lệch). Tổng 32 gen (còn ≈ 143). `Crab_Idle_9f`/`Crab_Move_9f` (256×256, AI) là bản dùng; bản cắt lớp giữ làm `Crab_Idle_Layered_9f`/`Crab_Move_Layered_9f` (320×320). `Crab_Snap`/`Crab_Recovery` vẫn cắt lớp (D-099). Mẹo chung: luôn ghim khung cuối = khung đầu cho clip lặp. |
| D-101 | Boss Water playable v0 (2026-10-03, user duyệt bộ 5 skill và yêu cầu "làm thử để tôi test"): `WaterBossCombatPlan.md` duyệt (Kìm Kẹp, Bong Bóng Giam, Lặn Phục Kích, Sóng Triều, Xoáy Nước + triều). Triển khai: `BossSkillId` thêm 5 id Water (không đổi id cũ), `BossDefinition` thêm `ultimateSkill` + số liệu Water + `CreateWaterCrabDefaults()`, skill ở `BossSkillsWater.cs`, `BossBubble`, `TideController` (mép nước theo chu kỳ 40/20/20 s, nước nông làm player chậm 0.6× và cua nhanh ×2), **`Player.ApplySlow` (hook mới, user duyệt ngầm bằng việc duyệt triều)**, scene `BossArena_Water` (nền D-097 + sóng animate D-098 + arena controller; **chưa có shrine/nghi lễ/Water Orb, chưa có object, summon bằng F6**), prefab `Bosses/WaterCrab` (clip Idle/Move AI D-100, Snap/Recovery cắt lớp D-099; Burrow/Emerge/Spit/Whirl **tạm dùng lại frame của Recovery/Snap**), thẻ Water của trụ teleport bật. Giữ chân và hút player: **hút đã làm** (dịch rigidbody 3.5/s trong 3 s), **giữ chân của Kìm Kẹp chưa làm** (chỉ hất). Khác thiết kế: Sóng Triều hất player thẳng xuống 3 đơn vị bằng dịch rigidbody. |
| D-102 | Boss Water hoàn thiện vòng chơi (2026-10-03, user: "bạn test cho tôi và hoàn thiện"): shrine ốc tù và + item **Water Orb** (`item.material.orb_water`, `Resources/Items/Materials/OrbWater.asset`) dùng lại `BossShrineBuilder.Apply(scene, offering)`; 4 **totem san hô** (gen Pixen 1 gen/ảnh, chọn bản A) bắn laser **màu aqua** (`SummonRitualFX.Play(..., beamColor)`, `BossArenaController._ritualBeamColor`); art mới: `ConchStatue.png`, `CoralTotem.png`, icon `OrbWater.png` (6 gen, còn ≈ 137). Clip **Burrow** dựng riêng bằng cắt lớp (cua chìm xuống cát + mờ dần, 0 gen), Emerge = Burrow chạy ngược; Spit/Whirl vẫn mượn frame Snap. Hiệu ứng xuất hiện/chết/chuyển phase theo boss (`BossDefinition.impactVfx/phaseVfx`: Earth giữ đá, Water dùng nước). Tấm nước của triều vẽ dưới lớp sóng animate (không che bờ). **Đã chạy một trận đầy đủ trong Play Mode** (player bất tử, tốc độ ×3): P1 A,B → P2 C,D,E → Xoáy sau 3 đợt → P3 F,G → chết → tượng hiện lại, triều rút; sai số kiểm thử: chưa đo cân bằng. |
| D-103 | SFX toàn game (2026-10-04, user: "lên kế hoạch hoàn thiện SFX toàn bộ… tự bạn test, không cần hỏi tôi"): Claude tự tìm Freesound (CC0 ưu tiên, CC BY có credit), build bằng pipeline `Tools/sfx` (cân RMS theo category), mở rộng `SoundFXManager` (pool, jitter, cooldown/voice limit, `PlaySfxAt`, loop) và gắn điểm gọi cho Combat, bộ 3 skill Player, Boss Earth + ritual/shrine/teleport, UI/Inventory/Quest/Commerce, World, Fishing, Farming, footstep fallback, ambience theo scene. **Boss Water và Boss Wind làm sau** (Boss Water hiện im). Thay D-082 (Codex triển khai) và duyệt hạ tầng D-082 | **Accepted từ yêu cầu — 2026-10-04**; đã verify EditMode 110/110 + Play Mode qua `RecentRequests`; **chờ user nghe test** | Chi tiết `SfxPipeline.md`; clip chọn mù theo metadata/phổ nên có thể cần đổi id sau khi nghe; không đổi logic gameplay/save | Audio / Skill / Boss production |
| D-104 | Hoàn thiện bộ skill Boss Water (2026-10-05, user: "phải đủ asset cho bộ skill", "làm SFX cho Boss Water"): **Kìm Kẹp giữ chân 0.6 s** khi trúng cả hai nhịp (hook mới `Player.ApplyRoot`/`IsRooted` trong `PlayerMovement`, chặn đi và dash, vẫn đánh/skill được; nhịp 1 chỉ hất 30% để nhịp 2 còn bắt được; `BossDefinition.clampRootSeconds`); clip riêng **Spit** (càng đưa lên miệng + cúi đầu) và **Whirl** (hai càng giơ, thân lắc) dựng bằng cắt lớp (0 gen) thay cho mượn frame Snap; **asset gen mới (Pixen + animate_image, 12 gen)**: `SandBurst_Hit` (cát bắn lúc lặn/trồi), `ClawSlash_Hit` (vệt càng chém), `TidalWall_Flow` (tường sóng triều, ghép ô thay cho thanh màu), `SandMound_Move` (gò cát; animation làm bằng code vì animate_image lỗi server 2 lần); vòi Xoáy dùng lại `WaterBeam_Flow` ghép ô; **SFX Boss Water** (`sfx.bossw.*`, 19 sound tổng hợp bằng `Tools/sfx/synth.py`, bank "Boss Water (Crab)") gắn vào mọi skill + awaken/phase/hit/recovery/death | **Accepted từ yêu cầu — 2026-10-05**; Play Mode đã chạy từng skill (âm thanh + hình), cân bằng chưa đo | `Player.ApplyRoot` là hook mới (user duyệt ngầm khi yêu cầu giữ chân); `Tools/fetch_vfx_sheet.py`, `Assets/Editor/VfxSheetImporter.cs` | Boss / Skill production |
| D-105 | Cua Water dựng lại với tư thế **hai càng giơ lên** (2026-10-05, user: cua bị mất chân trái và animation kì): gen `edit_image_pixen` (1 gen) từ concept D → `CrabUp_256.png` (đối xứng, đủ 8 chân); 9 clip cắt lớp mới (0 gen, `Tools/crab_up_recipe.py`): Idle (càng lên/xuống), Move, Snap (Kìm Kẹp: càng dang rồi sập vào giữa), Spit, Whirl, **Slam** (Sóng Triều: càng giơ cao rồi đập xuống), **Resonance** (gầm đổi phase), Recovery (càng rũ), Burrow/Emerge; Sóng Triều dùng clip Slam | **Accepted từ yêu cầu — 2026-10-05**; đã xem trong Play Mode | Thay các clip Idle/Move/Snap/Recovery/Burrow/Spit/Whirl của D-099/D-100/D-104; asset cũ `CrabCand_*` giữ để tham chiếu; `Tools/fetch_crab_clips.py` trỏ về bản mới | Boss / Art |
| D-106 | Boss Water chiến đấu tự nhiên hơn (2026-10-05, user nhận xét sau khi test): **cua luôn đuổi theo player** giữa các skill (`WaterChaseLoop`, nhanh ×2 khi nước nông); **Kìm Kẹp = dí và chém**: 3/3/4 nhát theo phase, mỗi nhát chạy tới sát player (7 đơn vị/s) rồi báo quạt ~0.55 s và chém, hai nhát liên tiếp trúng ⇒ giữ chân 0.6 s; **Bong Bóng = 3 đợt tỏa 360°** (đợt 1 ít, đợt 2 nhiều hơn, đợt 3 nhiều nhất: 8/14/20 → 12/22/32 theo phase, đợt sau xoay nửa bước để lấp khe), bong bóng nhỏ 0.65 và sát thương 0.7×; **thủy triều có asset** `TideEdge_Flow` (bờ nước + bọt, ghép ô dọc mép nước, chuyển động tạo bằng code vì animate_image làm hỏng frame; 5 gen) | **Accepted từ yêu cầu — 2026-10-05**; đã chạy trong Play Mode (cua đuổi và chém, 3 đợt bong bóng, bờ triều hiển thị), cân bằng chưa đo | **Bổ sung (2026-10-05):** vòng bong bóng giờ có **vạch báo cho từng bong bóng** (đường bay ~12 đơn vị, báo ≥0.55 s) để đọc khe né; cua **đi vòng qua trụ teleport và 4 totem** thay vì đi xuyên (`BossObstacle`, đẩy vị trí ra khỏi vòng vật cản trong `BossController.ClampInside`; đã kiểm tra: cua đi vòng quanh trụ, giữ khoảng cách 3.3) | Số liệu mới ở `BossDefinition` (`clampCutsByPhase`, `clampChaseSpeed`, `bubbleRingWave1/2/3ByPhase`...) | Boss / Combat |
| D-107 | Xoáy Nước của Boss Water đặc sắc hơn + totem có va chạm (2026-10-05, user: "4 tia laser chưa thấy điểm mạnh", "phải hiện tầm trước khi cast", "CoralTotem chưa có collider"): **hiện tầm trước**: đĩa đỏ vùng hút + vòng ngoài là tầm của vòi (≥1.4 s) và chỉ sau đó xoáy nước mới mở ra; **vòi = xúc tuộc nước** (art gen `TentacleBody_Flow`/`TentacleTip_Flow` từ ảnh Pixen, 2 gen) thay cho tia laser; số vòi tăng theo phase (4/5/6); vạch đường vòi báo ≥0.6 s trước khi quất; vòi **mọc dài ra khỏi cua**, **tăng tốc xoay rồi ĐẢO CHIỀU giữa chừng**, vòi trúng **hất player vào tâm**, lực hút vẫn kéo (45%) trong lúc vòi quay, kết thúc bằng **vòng nước bùng ra** (dash qua hoặc chạy ra). **CoralTotem**: collider rộng/cao hơn (2.1×2.7, phủ thân tượng), cua cũng đi vòng qua | **Accepted từ yêu cầu — 2026-10-05**; đã chạy trong Play Mode (đĩa báo, xoáy mở, xúc tuộc mọc ra), kiểm tra Rigidbody2D.Cast bị totem chặn; cân bằng chưa đo | `BossDefinition.whirlExtraJetsByPhase`, `whirlJetTelegraphSeconds`, `whirlPullDuringJets` | Boss / Combat |
| D-108 | 2026-10-05 | Boss Water: solid body collider and eased movement | Accepted | The crab gets a third `CircleCollider2D` (r 2.0, blocks the player; the old solid hurtbox keeps excluding all layers so skills/hits are unchanged). Chase movement uses `SteerSmooth` (acceleration 22 u/s²) with start/stop hysteresis (4.4 / 3.2) so the crab no longer jitters at the stop distance. Boss arenas are open rooms: steering + `BossObstacle` is enough; real pathfinding is deferred to regular enemies on tilemap maps (needs its own decision before implementation). |
| D-109 | Pathfinding cho enemy thường (2026-10-05, user: "Có cần nghiên cứu kĩ về Pathfinding không để sau này làm cho enemy nữa", chọn khuyến nghị an toàn) | Accepted; **đã implement 2026-11-26** (user: "code di chuyển cho Enemies và Animal thông minh hơn… hay cắm đầu vào object và bị kẹt"), mở rộng sang `WildlifeActor` | Tự viết A* trên grid bake từ Tilemap, tách thành `GridPathfinder` độc lập; `EnemyUniversal` chỉ gọi `FindPath` ở state Chase/Patrol/ReturnHome. Không dùng plugin ngoài ở bản đầu; lõi `FindPath` giữ sau interface để thay bằng plugin nếu quy mô tăng. Boss giữ steering + `BossObstacle` (D-106/D-108). Chi tiết: [EnemyPathfindingPlan.md](EnemyPathfindingPlan.md) | Trước khi implement (cần user duyệt plan) |
| D-110 | Map Boss Wind "Thiên Đài" (2026-10-05, user: "làm map Boss Wind trước", "thêm đám mây bay bay", "bỏ effect gió thổi qua thấy xấu") | Accepted | Scene `BossArena_Wind` dựng bằng `BossArenaWindBuilder` từ khung Earth: sân chữ thập 60×30 đơn vị trên biển mây cuộn (`SkyScroll`), tượng cú + 4 trụ gió (nghi lễ), đảo đá lơ lửng nhấp nhô (`AmbientBob`), mây trôi trước mặt người chơi + lá/lông (`SkyWeather`; hiệu ứng "gió thổi qua" đã bỏ theo user). Biên người chơi = `EdgeCollider2D` theo chữ thập; boss giữ trong chữ thập qua `ArenaPolygon` + `BossController.SetArenaPolygon`. Chưa có boss: summon không làm gì | Đã xong (boss: D-111) |
| D-111 | Boss Cú Thần Thiên Phong: art + kế hoạch skill (2026-10-05, user: "Gen cả Boss Cú Mèo, animation, lên kế hoạch bộ skill xịn sò, gen animation cast từng skill") | Accepted (user duyệt 6 skill, va đập mép, gió trôi thật — **sau đó user bỏ phần trôi (2026-10-05): gió chỉ là hiệu ứng mây/lá**, HP 2400/B 14/Bão Táp vỡ hai cánh ngang — 2026-10-05) | 6 skill + gầm đổi phase, cú tư thế cánh dang cắt lớp miễn phí, clip riêng mỗi skill; mép vực = va đập thay vì rơi; xem [WindBossCombatPlan.md](WindBossCombatPlan.md) | Đã code (xem WindBossCombatPlan.md §10) |
| D-112 | Buff Boss Cua + hồi đầy máu sau teleport (2026-10-06, user: "skill Boss Cua dễ quá… sau mỗi lần teleport máu full 100%") | Accepted | Cua: HP 2400→3000, moveSpeed 2.6→3.4, `difficultyDamageScale` 1→1.3, telegraph P1/P2/P3 = 0.85/0.75/0.65 (min 0.65/0.6/0.5), recovery 2.2/1.8/1.3, gap 0.35/0.3/0.2, ultimate mỗi 2 combo từ P2; BubbleTrap nhanh hơn (3→4.5) và đau hơn (0.9→1.1), ClawClamp windup 0.9→0.7, SandAmbush đuổi 2→2.4 s tốc độ 6→7.5, TidalWave báo trước 1.5→1.1 s tốc độ 14→16; combo A = Bubble song song Clamp, D thêm Clamp. Dữ liệu ở `WaterCrabBoss.asset` + `CreateWaterCrabDefaults`. `SceneTravelArrival` hồi đầy máu và stamina sau mọi lần teleport (cả về làng) | Đã code; chờ user chơi thử và chỉnh |
| D-113 | Thiết kế lại bộ skill Boss Cua (2026-10-06, user: "xem lại skill của boss Water, hoặc làm lại, đơn giản quá" → "Duyệt") | Accepted | 8 skill: Kìm Kẹp (lao theo chỗ né + xoay 360° cuối), Bong Bóng (vòng bong bóng + **bong bóng nổ** thành tia chữ thập, trúng thì root), Cát Lún (gò giả + **sóng xung kích** khi trồi), Sóng Triều **hai chiều** (backwash, làm chậm), **Cua Lăn Giáp** (lăn 2–4 đoạn, re-aim, choáng sau đó = đòn phạt ×1.5), **Tia Chéo Totem** (4 totem quét tia), **Triệu Cua Con** (giết hết trước khi nổ ⇒ Cua lộ yếu điểm ×1.4), Xoáy Nước + **xoáy nhỏ**. Id mới thêm cuối `BossSkillId` (không đổi id cũ); số liệu trong `BossDefinition` (block "Water kit v2"); combo P1 A–C, P2 D–G, P3 H–J. Art mới bằng Pixellab: chưa gen (tạm tái dùng VFX/clip có sẵn) | Đã code, đo audit; chờ user chơi thử |
## Quy tắc cập nhật

Mỗi decision khi Accepted cần ghi:

- Ngày và người/nhóm chốt.
- Lý do.
- Hệ thống/tài liệu bị ảnh hưởng.
- Có cần migration data hoặc UI không.

Ví dụ:

```text
D-005 — Accepted — 2026-xx-xx
Manual save bị khóa khi player đang trong combat hoặc trong danger area.
Lý do: tránh restore enemy/projectile transient state phức tạp ở version đầu.
Ảnh hưởng: CombatState query, Pause save button disabled reason, QA save matrix.
```

## Chi tiết quyết định Phase 4 — 2026-08-22

```text
D-020 — Accepted — 2026-08-22 — Claude (Phase 4 baseline, người dùng xác nhận)
Domain code (InventoryManager/EquipmentManager/PlayerSpawnReadinessSource) chỉ biết
IItemResolver.TryResolve(itemId, out item); ResourcesItemResolver (Resources.LoadAll) là
implementation duy nhất hiện có. Lý do: tách domain khỏi cơ chế load cụ thể, cho phép đổi backend
(Addressables, catalog asset) sau này mà không sửa domain logic.
Ảnh hưởng: Assets/Scripts/Inventory/IItemResolver.cs, ResourcesItemResolver.cs;
InventoryManager.LoadFromSaveData(resolver overload); PlayerSpawnReadinessSource.

D-021 — Accepted — 2026-08-22 — Claude (Phase 4 baseline, người dùng xác nhận)
Authoring tiếp tục dùng typed asset reference (ItemSO/EquipmentItemSO) trong Inspector
(ItemDatabase.Entry.item, EquipmentCatalog arrays); ranh giới save/runtime chuyển sang stable
itemId (string) qua resolver. Không đổi gì ở authoring layer hiện có.
Ảnh hưởng: không có thay đổi asset/authoring; chỉ xác nhận pattern đã tồn tại là đúng hướng.

D-022 — Accepted — 2026-08-22 — Claude + người dùng (đã hỏi trực tiếp trước khi code)
Lý do: 60 itemId hiện tại (dạng sword_lvl1) chưa theo convention dot-namespace trong
DataAssetStableIdInventory.md, nhưng bulk-rename 60 asset là rủi ro cao (có thể vỡ
ItemDatabase/EquipmentCatalog reference) và không phải "thay đổi nhỏ nhất có thể kiểm chứng".
Chưa có save nào release nên không có migration cần thiết — chỉ cần chốt rằng dạng legacy này
CHÍNH THỨC là stable ID hợp lệ.
Ảnh hưởng: ContentValidation.md giữ nguyên legacy ID ở mức Warning; DataAssetStableIdInventory.md
migration gate "chốt mapping" coi như đã hoàn tất bằng quyết định này, không phải bằng rename.
```

## Chi tiết quyết định Phase 6 — 2026-08-22

```text
D-014 — Accepted — 2026-08-22 — Claude (Phase 6 baseline)
Obtain objective hỗ trợ hai semantics tách biệt qua field ObtainObjectiveMode trên
QuestObjectiveDefinition thay vì một rule ngầm định áp cho toàn hệ thống Quest:
- CountAcquired: counter tăng theo InventoryItemAdded, không giảm khi item bị dùng/bán/equip.
- RequirePossession: không dùng counter; kiểm tra InventoryManager.HasItemId(itemId, targetCount)
  mỗi khi có InventoryItemAdded khớp target, hoàn thành objective ngay khi đang sở hữu đủ.
Ly do: TutorialAndQuestProgression.md yeu cau ro "khong tron hai semantics trong cung type ma
khong co field cau hinh ro" -- field tuong minh de designer chon dung y muon tung quest thay vi
Claude tu quyet dinh mot rule chung.
Anh huong: Assets/Scripts/Quest/ObtainObjectiveMode.cs, QuestObjectiveDefinition.cs,
QuestManager.HandleObtain, InventoryManager.HasItemId (moi, additive).
```

## Chi tiết quyết định Phase 8 — 2026-08-23

```text
D-015 — Accepted — 2026-08-23 — Claude (Phase 8 baseline)
ResourceNodeInteractable luu nextRespawnUtcTicks = DateTime.UtcNow.Ticks + respawnDuration tai thoi
diem harvest. IsAvailable so sanh truc tiep saved ticks voi DateTime.UtcNow.Ticks hien tai -- khong
Update()/polling moi frame, khong tick nen tang. Vi dung UTC tuyet doi (khong phai playtime tich luy
trong game), thoi gian thuc troi qua ke ca luc ung dung dong deu tu nhien duoc tinh vao respawn --
day la lua chon don gian nhat thoa man "khong lam save phinh", khong phai gia dinh ngam ve balance.
Chua co catch-up/rate-limit/batch simulation cho truong hop offline rat dai (vi du hang tram node
respawn dong loat) -- de lai cho phase sau neu game design can gioi han.
Anh huong: Assets/Scripts/World/ResourceNodeInteractable.cs, WorldObjectState.NextRespawnUtcTicks,
WorldObjectSaveData.nextRespawnUtcTicks.
```

## Chi tiết quyết định Phase 9 — 2026-08-23

```text
D-017 — Accepted — 2026-08-23 — Claude (Phase 9 baseline)
Prompt xac nhan chi hien khi GameSessionManager.IsDirty == true. GameplaySessionController.
RequestReturnToMainMenu()/RequestQuit() fire OnConfirmationRequired(kind) va khong tu lam gi khac --
UI hien popup roi goi ConfirmSaveAndReturn/ConfirmReturnWithoutSaving/CancelReturnToMainMenu (hoac
ban Quit tuong ung). Cancel khong doi GameState (dung "popup xac nhan la UI navigation con" cua
UIAndInteractionFlows.md). Save-and-X chi thuc su chuyen scene/quit sau khi ghi file thanh cong;
that bai giu nguyen Paused va bao OnOperationFailed.
Anh huong: Assets/Scripts/GameManagers/GameplaySessionController.cs,
GameplaySessionConfirmationKind.cs, GameplaySessionOperationResult.cs.

D-024 — Accepted — 2026-08-23 — Claude (Phase 9 baseline)
Ly do: RuntimeArchitecture.md "Event rules" da de nghi pattern IsRestoring nhung chua co
implementation cu the cho dirty-tracking; task Phase 9 yeu cau de xuat contract toi thieu neu chua
chot. Field/gameplay progression that su moi lam dirty; di chuyen don thuan khong dirty vi muc dich
dirty-flag la canh bao "co the mat tien do chua luu khi roi gameplay", khong phai theo doi moi thay
doi vi tri.
Anh huong: Assets/Scripts/GameManagers/GameSessionManager.cs (IsDirty/IsRestoring/MarkDirty/
ClearDirty/BeginRestore/EndRestore), SessionDirtyTracker.cs (moi), Assets/Scripts/World/
WorldDomainEvents.cs (moi), PlayerSpawnReadinessSource.cs (boc RestoreAll trong BeginRestore/
EndRestore).
```

**D-005 (Save khi combat) và D-012 (Autosave) vẫn `Proposed`, KHÔNG triển khai ở Phase 9:**
project hiện chưa có khái niệm "combat state"/"danger area" nào trong `GameStateManager` hay domain
khác để D-005 có thể bám vào (không có state/flag nào đánh dấu "đang combat"); D-012 (autosave) nằm
ngoài phạm vi Phase 9 theo đúng ghi chú "Chưa có ở foundation; manual save trước" — Phase 9 chỉ làm
manual Save Game. Không tự chế một cơ chế combat-lock để "xong" D-005 vì sẽ là quyết định gameplay
chưa được xác nhận; để lại nguyên trạng cho phase sau khi có combat state thật.

## Chi tiết quyết định D-019 — 2026-09-07

```text
D-019 — Accepted — 2026-09-07 — Claude (theo yêu cầu trực tiếp của người dùng)
MapNhat được chốt làm world scene production chính thức đầu tiên. Lý do: người dùng muốn mang toàn bộ
gameplay UI (HUD, Pause, Inventory/Equipment, Settings, Quest, Shop/Crafting, Tutorial) sang MapNhat và
dùng chung một GameStateManager/UI state machine với DemoScene, thay vì chỉ dừng ở portability
smoke-test như trạng thái trước đó. DemoScene giữ nguyên vai trò integration playground (D-001 không
đổi). Kế hoạch triển khai chi tiết: MapNhatUiStateMachinePlan.md.
Ảnh hưởng: Assets/Scenes/MapNhat.unity (thêm _UI + _SceneContext service đầy đủ), có thể ảnh hưởng
Build Settings/SceneFlowService target khi có nhiều world scene sau này. Chưa xác định topology cho
world scene thứ ba trở đi; sẽ đánh giá lại khi có nhu cầu cụ thể.
```

## Những quyết định không được hard-code trước khi chốt

- Hình phạt khi chết.
- Save/load trong combat.
- Offline resource regeneration.
- Character appearance serialization.
- Daily Quest reset clock.

Code foundation nên cung cấp extension point nhưng không tự chọn gameplay rule thay designer.
# Player HUD and transient stamina

- **Status:** Accepted — 2026-08-25.
- DemoScene/world gameplay HUD hiển thị đúng Health và Stamina ở góc trái trên Canvas.
- Stamina là tài nguyên runtime không persistent: drain khi sprint có chuyển động, regenerate khi ngừng;
  không thay đổi save schema/version. Presentation dùng prefab và event từ `PlayerStat`, không sở hữu state.

# Character Popup read-only equipment overview

- **Status:** Accepted — 2026-08-26.
- Character Popup mở từ phím `C` hoặc Stat Button trong UnifiedGameplayHUD và dùng
  `GameplayMenuPage.Character` đã có.
- Equipment preview chỉ đọc state từ `EquipmentManager`; không cho kéo thả, tháo hoặc thay item trong
  popup. Mọi tương tác equipment vẫn thuộc Inventory/Equipment UI hiện có.
- Character Stat panel chỉ trình bày các giá trị runtime từ `PlayerStat`; không sở hữu stat calculation,
  equipment mutation hay save data.

# Dialogue UI visual language

- **Status:** Accepted từ yêu cầu — 2026-08-26.
- Dialogue dùng bộ LightFantasy module gỗ sồi, parchment, vàng cổ, lá xanh và sapphire đồng bộ HUD,
  Quest và Tutorial.
- Portrait, nameplate, text area, choice button và continue indicator là presentation tách rời; tên NPC,
  nội dung và lựa chọn dùng TMP/Digital Disco, không bake vào texture.
- Dialogue UI không sở hữu quest outcome, shop/crafting transaction hoặc save data.

# Orynthals intro cutscene

- **Status:** Accepted từ yêu cầu content — 2026-09-06.
- Intro gồm Logo Intro, năm clip truyện, và Outro Transition; data asset giữ stable cutscene/segment ID,
  còn Timeline chỉ điều phối thứ tự presentation.
- New Game và Development preview có thể phát Intro; Continue không phát lại. Skip cinematic không
  ghi save, không đổi quest/tutorial/world progression.
- `GameState.Cutscene` dừng world và khóa gameplay input, nhưng cho phép UI/cursor để người chơi điều
  khiển thoại hoặc skip.

# Persistent chest left-click and delayed loot commit

- **Status:** Accepted từ yêu cầu — 2026-08-26.
- Chest dùng Interact cursor và chuột trái trong phạm vi; phím `Gameplay/Interact`/E không mở chest.
- Chest chạy đủ animation mở bốn frame trước khi tạo loot presentation. Loot chỉ được commit vào
  Inventory sau khi bay tới Player; persistent opened state chỉ đổi sau khi transaction thành công.
- Hệ thống kiểm tra sức chứa trước khi bắt đầu và kiểm tra lại trước khi tạo loot. Nếu không thể commit,
  chest trở về trạng thái đóng, không mất reward và vẫn có thể thử lại.

# D-043 — Equipment crafting accordion

- **Status:** Accepted từ yêu cầu — 2026-09-25.
- Crafting UI dùng đúng bảy mục `Head`, `Body`, `Foot`, `Ring`, `Necklace`, `Shield`, `Sword`; các mục
  luôn hiện theo thứ tự cố định và chỉ một mục được xổ danh sách blueprint tại một thời điểm.
- Chọn category chưa hiển thị chi tiết món. Chỉ sau khi chọn blueprint, panel chi tiết mới render output,
  icon nguyên liệu và số lượng `đang có/cần`.
- UI crafting equipment không hiển thị recipe Consumable/Material/Other và không có thanh kinh nghiệm
  crafting. Transaction/data ownership vẫn thuộc `CraftingManager`; UI chỉ render và phát intent.

# D-044 — Character Popup unified outer board, independent inner frames

- **Status:** Accepted từ yêu cầu — 2026-09-26.
- Character Popup dùng một outer board Dark Inventory thống nhất cho toàn `Window 760×410`, giữ hai
  vùng nội dung Equipment và Character Stats cùng divider dọc.
- Outer board không bake các khung nội dung. Title, LevelBadge, bốn stat section và bảy equipment slot
  là các `Image` riêng; title/level và stat section dùng sprite 9-slice để đổi kích thước độc lập mà
  không phải gen lại outer board.
- Text, icon trang bị, value động và CloseButton tiếp tục là object runtime; thay đổi chỉ thuộc
  presentation, không đổi `CharacterPopupUI`, `EquipmentManager`, `PlayerStat` hoặc menu lifecycle.

### D-118 presentation correction — 2026-10-16

Owner requested SkillHUD polish after square overlays, illegible icons and misaligned keys.
Keep the accepted four Q/E/R/T diamonds plus larger Shield and existing shared source prefab.
Use an explicit diamond sprite for radial cooldown and block highlight, hidden mask graphics to
clip enlarged icons inside frames, and source-space font sizing consistent with RectTransforms.
Ready/empty cooldown layers are disabled; Shield tint reduced to preserve icon contrast.
No gameplay, catalog, save or progression contract changes.

D-118 presentation follow-up (2026-10-16): owner screenshot confirmed prior slot geometry remained
offset. Correct interior centers and 210/260 source-unit diameters recorded in SkillProgression.md;
shared prefab rebuilt and isolated Editor render visually verified. Accepted layout/behavior unchanged.

### D-118 / D-116 icon V2 continuation — 2026-10-16

Owner explicitly requested regenerating all twelve skill icons with backgrounds, complete smaller
art inside HUD diamonds, plus Shield matching the current shader. V2 uses opaque elemental
backgrounds, superseding V1 transparent-motif presentation for these consumers. V1 remains preserved.
Shield palette follows actual material ivory rim (1,.98,.9) and olive glass (.6,.6,.47).
Catalog/panel now reference V2; stable skill IDs, costs, cast kinds, progression/save unchanged.
HUD separate UI material preserves complete square art in the diamond inscribed square and blends
its outer margins into an elemental backdrop. See SkillIconV2.md for exact prompts and verification.

### D-116 / D-118 shared icon composition — Accepted 2026-10-17

Owner authorized implementing the reviewed fix for HUD icons too small and square art exposed
inside SkillPanel hexagons. Preserve V2 visual identity; add transparent motif derivatives and a
shared presentation-only Sprite/hull catalog. Shape backgrounds and foregrounds are separate UI
layers; normalized alpha hulls size motifs inside fixed socket axes. Existing catalog identity,
progression, costs, input and save contracts unchanged. Builders and both source prefabs updated.
Supersedes the V2 48%-square HUD composition. See SkillIconSharedPresentation.md.

## Skill Point budget — owner request 2026-10-22 (D-116 continuation)

Owner replaces unlimited level awards with a catalog-derived learning budget: current twelve skills
cost 3 × (2 + 3 + 4 + 5) = 42 points total. Keep +1 per gained level, but available points never
exceed the total cost of known unlearned skills. Spending does not reopen award capacity beyond
that remaining cost. At all skills learned, points remain zero even on subsequent level-ups.
PlayerStat binds the serialized catalog (or the existing Resources catalog once at composition);
missing catalog fails closed with zero award budget. UI continues reading player-owned state.
Restore clamps legacy surplus in runtime only, preserves learned/unknown IDs and loadout, never
grants points and never writes the source DTO/file. Save V13 fields and migration remain unchanged;
normal explicit saves capture the normalized balance. No automatic test runs or Play Mode transitions
per existing owner workflow. Regression source added for cap, spending, legacy surplus and all learned;
manual gameplay/build acceptance pending.

## D-118 mana and cooldown continuation — Accepted, owner request 2026-10-22

Supersedes the earlier no-mana scope and aim-start cooldown timing. All twelve skills use catalog
manaCost and cooldownSeconds. Initial tier 1/2/3/4 tuning for Water/Earth/Wind: mana 8/16/24/35,
cooldown 2/6/10/18 seconds. Builder defaults and live catalog match; tooltip displays both values.
Aim entry checks mana and cooldown. Confirmation rechecks gameplay/alive/learned/equipped state,
consumes mana through PlayerStat.TryConsumeMana once and starts cooldown before spawning effects.
Cancel or missing prefab (no aim started) spends nothing; mana lost during aim prevents effects.
Existing slot-keyed cooldown and scaled gameplay clock retained per D-118; HUD reads same gate.
No new regen policy, save field, schema change or Shield change. Mana remains the existing runtime
resource; cooldown remains transient. Automatic tests/Play Mode remain owner-controlled.
Manual acceptance pending: each of twelve casts, insufficient mana, exact cost, cancel, pause,
missing prefab, loadout changes during aim, HUD overlay and PlayerHUD mana refresh.

### SkillHUD countdown text — owner request 2026-10-22, D-118 continuation

Four Q/E/R/T icons show centered white Digital Disco cooldown seconds, rounded up (18…1),
above the radial overlay with dark outline. Ready/empty slots hide numbers. Remaining time comes
from the same SkillTestHarness deadline as the cast gate and radial overlay, using scaled time.
Shared GameplayUIRoot prefab receives a targeted text-only upgrade; full builder also creates texts.
Shield, cooldown tuning and save remain unchanged. Prefab wiring statically checked; Unity MCP stopped answering after refresh, so compile/editor verification remains pending. Owner manual
gameplay and visual acceptance pending; no automatic tests or Play Mode transitions.

### Mana recovery and Shield guard — owner request 2026-10-22, D-118 continuation

Mana still spends only on confirmed casts. PlayerStat now regenerates 3 mana/second after
a 2-second delay from positive spending, only during living gameplay. T remains loadout slot 3;
key polling is independent and failed learned/mana/cooldown gates log a readable reason.
DemoScene ultimate prefab references are present; exact owner T failure still requires reproduction.
Shield supersedes the old 70% mitigation: full block, no HP loss/hurt animation/knockback/hurt sound
or hurt invulnerability on blocked hits. Holding drains existing 20 stamina/sec without passive
stamina regeneration; each blocked hit additionally drains 15 stamina. Last exhausting hit is blocked
in full, clamps stamina to zero and breaks guard; subsequent hits damage normally. Exhaustion locks
reactivation for 1 scaled second, including while RMB remains held; stamina can recover during lockout.
All resource/break rules live in PlayerStat; Player owns input, VFX and hurt routing. No save changes.
Initial tuning is serialized on PlayerStat. Owner manual acceptance remains pending; no automated
test run or Play Mode transition. Compile checks recorded separately after implementation.

Verification for mana/shield continuation: Unity compile completed with zero Console errors.
Read-only Editor inspection resolves Player, SkillCatalog and all three ultimate prefab references
on the active DemoScene bridge. No missing T ultimate reference found. All cast rejection gates now
log their reason when the key is pressed. No live T reproduction or gameplay acceptance is claimed.
Shield state/VFX are cleared when Player disables; cooldown deadline remains in PlayerStat.

### Shield single-hit break — owner request 2026-10-22 (supersedes stamina guard above)

Shield costs no stamina to activate, hold or absorb a hit, and can activate at zero stamina.
A blocked hit deals zero HP damage, immediately clears guard and starts a 5-second scaled
cooldown in PlayerStat; Player hides VFX immediately through the Blocked result path.
No hurt/knockback on that hit; following hits use normal damage. Holding RMB cannot bypass
the lockout; after expiry it may raise the shield again. Manual release has no hit cooldown.
Passive stamina recovery continues while holding. No save or schema changes.

HP investigation (read-only Editor inspection): active DemoScene Slime1/Slime2/Goblin/ForestGuardianBoss
attack profiles each author 20 raw damage. Player base HP 100, Defense 2, growth +3 HP/+0.15 Defense
per level. At level 101 without equipment this gives 400 max HP, 17 Defense, and 3 damage per hit
(0.75% HP). HUD fill correctly uses current/max HP. Equipment Defense/DamageReduction may lower
this further; 0.45-second hurt invulnerability can also suppress overlapping hits. No live high-level
loadout/HP measurement was performed. Damage formula/tuning unchanged; balance revision requires
a separate owner choice. Owner manual single-hit shield/gameplay/build acceptance pending.

### Shield HUD countdown — owner request 2026-10-22

ShieldSlot now includes the same centered white outlined Digital Disco countdown as Q/E/R/T.
SkillHUDController reads PlayerStat.ShieldCooldownRemaining directly (5…1, hidden at ready);
shared prefab and builder/targeted upgrade include the Shield text. No guard/resource/save changes.
Owner manual visual/gameplay acceptance pending; no automated tests or Play Mode transitions.

### Shield radial overlay — owner request 2026-10-22

Shield now mirrors the skill slots' 72%-black diamond Radial360 cooldown overlay. Controller uses
remaining / PlayerStat.ShieldCooldownSeconds from the same five-second guard deadline; countdown
text is last sibling above overlay for readability. Builder and targeted prefab upgrade synchronized.
No gameplay timing/save changes. Owner manual visual acceptance pending, no Play Mode/test run.

## MapNhat skill UI/casting and dash promotion — owner approved 2026-10-22

Owner accepted DemoScene presentation and requested production promotion (D-085/D-116/D-118).
Bootstrap owns the connected SkillPanel prefab; MapNhat contains one PlayerSkillCasting prefab instance,
with explicit local Frawand Player binding and shared SkillCatalog. New reusable casting prefab
Assets/Prefabs/Skills/PlayerSkillCasting.prefab carries all twelve behavior prefab configurations
from DemoScene, with no demo controls or scene Player reference baked into the source.
Shared SkillHUD already comes from Bootstrap's GameplayUIRoot prefab, including Shield radial/text
cooldowns; no duplicate HUD is added to MapNhat. SkillFX child promoted to local Player and
SkillFX/Shield renderers bound. Existing shared Player Animator and PlayerInput supply dash.
MapNhat Player dash allow-list and new-component default include DemoScene/MapNhat; tuning remains
3.2 units / 0.2s, 0.8s cooldown, 20 stamina and 0.12s initial invulnerability.
Learning, mana, shield, cooldown and save V13 use existing shared runtime contracts, no regrant/reset.
Editor validation: one Bootstrap panel, one MapNhat bridge, local Player/catalog and every skill prefab resolved, Dash action
exists, shared HUD count one. MapNhat stays active, source DemoScene read additively then closed
without saving it. Owner manual New Game/Continue, P, Q/E/R/T, Shield and Space/gamepad smoke
acceptance and Player build remain pending; no automated tests or Play Mode transitions performed.

### UI ownership correction — owner clarified 2026-10-22

SkillPanel and SkillHUD belong to persistent Bootstrap. SkillPanel prefab is instantiated once
in Bootstrap; MapNhat and DemoScene local copies are removed to avoid duplicate P input handlers.
MapNhat retains PlayerSkillCasting, local Player/FX binding and dash configuration. SkillPanel
already rebinds PlayerStat.Instance as sessions change and gates P to Playing/Skills state;
scene unloading does not own the shared UI lifetime. No save/gameplay tuning changes.

2026-10-22 owner-approved Quest Offer art refresh: three built-in ImageGen pixel sprites, shared prefab/builder synchronized and isolated Editor render reviewed. Details/prompts/remaining gameplay acceptance: [Quest Offer visual refresh](QuestOfferVisualRefresh.md).

2026-10-22 owner-requested twelve-skill MapNhat VFX audit: ground/water terrain renderers promoted
to Ground1 (all terrain and water) below Default. Ground VFX retain documented negative orders below actors;
MapNhat terrain must not use Default above these effects. Earth 4 rune rendering verified with an
isolated Editor sample. Details, affected skills, changed map layers and manual acceptance limits:
[MapNhat skill sorting audit](SkillMapNhatSortingAudit.md).

2026-10-22 owner request: remove Minimap from Bootstrap shared HUD; QuestTracker moves top-right with no background, separate category/objective icons and generated pixel-art header separator. FullMap (M) retained. Implementation/prompt/acceptance: [QuestTracker refresh](QuestTrackerTopRightRefresh.md).

### Water regression correction — 2026-10-22

The initial split of water into Ground0 was incorrect: it forced all water below all grass,
regardless of the existing per-renderer orders. Owner screenshot exposed hidden lake/river regions.
All four water renderers now share Ground1 with the other migrated terrain renderers; original
orders -6/-5/-4/-1 retained. This restores the original terrain/water interleaving while keeping
all ground below Default negative-order VFX. Trees/buildings/actors untouched.
Full-map Editor render verified: Captures/Skills/mapnhat_water_restored_editor.png.
No Play Mode transition or runtime cast acceptance claimed.

### Act I "A Stop in Heorte" quest flow replaces the Wigheard/Cenhelm tutorial chain — 2026-11-01

Owner-authored Heorte intro quest flow (9 quests: `quest.act1.new_journey` through
`quest.act1.far_from_your_kind`) replaces the entire previous MapNhat tutorial/main chain
(`quest.trainer_greeting`, `quest.equip_weapon`, `quest.trainer_killquest`,
`quest.tutorial.crafting.001`, `quest.main.001`) rather than running alongside it. "Heorte" is the
in-fiction name for the village the `MapNhat` scene represents; the scene/file name is unchanged.
`quest.side.potion_supply.001` and the three `quest.debug.*` quests are untouched. No quest in this
Act is marked `isMainQuest`/`isTutorialQuest`; `QuestManager.MainQuestUnlocked` stays permanently
unreachable until Act 2 defines its own Tutorial Quest chain — this is accepted, not a bug.

New `QuestObjectiveType` values `Replant` and `Fish` (appended after `Equip`, never inserted, since
`_type` serializes by enum index). "Visit smithing station" / "Visit suspicious merchant" (Quest
4/5) deliberately reuse `Talk` against `npc.town.artificer` / `npc.town.hermetist` instead of a new
`VisitStation` type, because no physical station GameObject exists yet; `QuestManager` exposes
`IsSmithingStationUnlocked` / `IsBlackArtsStationUnlocked` (derived from quest completion, no new
persisted state) for whatever station interactable is built later to read.

Quest 2-3 ("Back to Eadric") is authored as two chained quests, `quest.act1.back_to_eadric` then
`quest.act1.back_to_oswin`, because `QuestDefinition` supports only one `giverNpcId`/`turnInNpcId`
per quest. `TrainingAreaQuestFlow.cs` (name kept to avoid a scene GUID/class-identifier change) now
glues `quest.act1.stocking_up` → `quest.act1.back_to_fields` and `quest.act1.back_to_eadric` →
`quest.act1.back_to_oswin`, the two links with no NPC giver.

New content added: items `item.crop.grape`, `item.crop.lemon`, `item.material.meat`,
`item.drink.carrot_juice`, `item.drink.grape_juice`; crops `crop.grape`/`crop.lemon` in
`FarmingCatalog` (growth-stage sprites and icons borrowed from the existing Carrot sprite sheet as
an explicit placeholder, owner-approved, pending real art). "Training Sword" needed no new item --
`sword_lvl1` was already named exactly that. The two Oswin "food" rewards reuse the existing
`item.food.bread` as a placeholder dish. Carrot/Grape Juice added to `Shop_TraderDrinks` (Cuthbert).

Two production bridges were missing and are added as part of this change, not scoped to Act I
specifically: `FarmPlot` harvest now also raises `QuestDomainEvents.ResourceGathered` (Gather
objectives were previously unreachable from real farming), and `FishingMinigameController` now
raises the new `FishCaught` on a successful catch. `FarmPlot` planting raises `CropReplanted`.

Known side effect, not fixed in this pass: `MannequinAttackIndicator.cs` still hard-codes
`quest.trainer_killquest`, which no longer exists in any `QuestCatalog`; its attack-arrow nudge is
now permanently inert. Nothing in Act I's content re-introduces a "kill training dummies" objective
to redirect it to, so it is left as dead code pending a decision on whether that mannequin
tutorial beat still belongs anywhere.

Full flow detail, objective tables and content list: see "Production content in `MapNhat`" in
[Tutorial and Quest Progression](TutorialAndQuestProgression.md).

#### Follow-up — real NPC dialogue wiring, not just QuestManager plumbing — 2026-11-01

Owner feedback: quests must be accepted via dialogue with the actual giver NPC, and that NPC must
show a "!"/"?" marker while it has something to offer/turn in. Testing this against real
`QuestNpcInteractionUI` interactions (not just raw `QuestDomainEvents.Raise*` calls, which the
first Play Mode pass used) surfaced that this was not actually wired:

- Oswin, Eadric, Merric, Agnes and Cuthbert had only `TraderNpcInteractionUI` (dialogue -> Shop/
  Crafting only) -- no component on them ever called `QuestNpcInteractionService`. None of their
  Act I quest stages could be accepted or turned in by an actual player; the first Play Mode pass
  only looked correct because it drove `QuestManager`/`QuestDomainEvents` directly. Fixed by merging
  commerce-outcome handling (Shop/Crafting/Storage) into `QuestNpcInteractionUI` and swapping all 5
  NPCs from `TraderNpcInteractionUI` to it, duplicating Wigheard's `QuestMarker`/`Feedback` UI
  children onto each so the "!"/"?" marker has somewhere to render. Their existing shops/dialogues
  are unaffected.
- `quest.act1.stocking_up` ("Talk Oswin, then talk Eadric" as one quest) could never resolve
  Eadric's dialogue: `QuestNpcInteractionUI` only resolves a quest it is the giver/turnIn for, never
  one it is merely the current mid-quest Talk objective's target. Split into
  `quest.act1.stocking_up_oswin` -> `quest.act1.stocking_up_eadric`, each single-NPC, matching the
  working `back_to_eadric`/`back_to_oswin` pattern.
- Two `TrainingAreaQuestFlow` glue links were wrong and removed (auto-accepting
  `quest.act1.stocking_up_eadric` after `stocking_up_oswin`, and `quest.act1.back_to_oswin` after
  `back_to_eadric`): both quests have a real giver, so auto-accepting jumped them straight to
  Active, skipping the `Available` state the marker/dialogue resolution needs -- the giver fell back
  to its generic greeting dialogue instead. Glue now only covers `quest.act1.back_to_fields`, the
  one quest with no giver NPC at all.

Verified end-to-end in Play Mode via reflection-driven `OnTriggerEnter2D` + `QuestNpcInteractionUI.
TryInteract()` + `DialogueUI.Continue()` + `QuestAcceptPopupUI` accept, i.e. the real pipeline a
click would drive, not a shortcut: all 9 quests show their own authored dialogue line at the right
NPC, the "!" marker correctly moves from Wigheard -> Cuthbert -> Oswin -> Eadric as each completes,
and both station-unlock flags end `true`. Nine `DialogueDefinition` assets authored under
`Assets/Resources/Dialogue/Act1*.asset` for this (one per quest-NPC pairing); `quest.side.
potion_supply.001` (Village Elder) confirmed still `Locked` throughout and `Available` only once
`quest.act1.far_from_your_kind` completes.

#### Follow-up correction — single uninterrupted chain — 2026-11-01

Owner feedback: `quest.side.potion_supply.001` (Village Elder / Cenhelm, `npc.town.elder`) had no
prerequisite, so it was `Available` from game start alongside `quest.act1.new_journey`, breaking
the intended single NPC-to-NPC chain for the whole Act. Fixed by adding
`quest.act1.far_from_your_kind` as its prerequisite, so it only unlocks after Act I finishes.
Verified in Play Mode: only Wigheard's quest is `Available` at start; the Elder's quest stays
`Locked` through the entire chain and flips to `Available` only once
`quest.act1.far_from_your_kind` is `Completed`. No other quest in the catalog has both an empty
prerequisite list and a `giverNpcId` besides `quest.act1.new_journey`, so nothing else can
interrupt the chain.

#### Follow-up — explicit turn-in visit + Input Tutorial repair — 2026-11-02

Owner feedback: (1) every quest with a giver completed itself the instant its last objective fired
(sometimes mid-conversation with the very NPC that gave it), with no deliberate "hand it in"
moment, and the next NPC's "!" marker appeared immediately -- felt like skipping ahead rather than
finishing a quest; (2) the first quest (the Training Sword) never guided the player to equip it or
practice on a dummy.

Root causes and fixes:

- `QuestManager.ProgressMatching` auto-completes a quest the instant its objectives finish *only*
  when `AutoTurnIn` is set, and `QuestNpcInteractionUI.CompleteDialogueInteraction`/
  `HandleQuestDecision` additionally called `TryPerformTurnIn()` unconditionally at the end of
  *every* interaction -- including the one that had just accepted the quest. For any quest whose
  giver is also its own Talk objective target (`new_journey`, `ring_of_forge`,
  `far_from_your_kind`, `back_to_eadric`, `back_to_oswin`, `stocking_up_oswin`,
  `stocking_up_eadric`), this collapsed accept + complete + reward into one click. Fixed by (a)
  setting `_autoTurnIn: 0` on all 8 Act I quests with a real `giverNpcId`/`turnInNpcId`, and (b)
  guarding both UI methods' `TryPerformTurnIn()` call behind `offered == null`, so turning in never
  happens in the same interaction that just accepted the quest -- it always needs a separate later
  visit, even to the same NPC standing in front of the player. `quest.act1.back_to_fields` (no
  giver NPC) and `quest.act1.cast_a_line` (already `autoTurnIn: 0`, fishing happens away from
  Oswin) are unaffected and keep completing exactly as before. Verified in Play Mode via the real
  `QuestNpcInteractionUI.TryInteract()` pipeline: after accepting `new_journey`, status is
  `ReadyToTurnIn` (marker shows "?", no sword, Cuthbert still `Locked`) until a second, separate
  interaction turns it in (status `Completed`, sword granted, Cuthbert's "!" marker appears).
- The Input Tutorial chain (`Tutorial_TutorialArea.asset`: Move -> Sprint -> WaitForTrainer ->
  OpenInventory -> EquipItem) -- the system meant to guide exactly this "equip the sword" beat --
  was silently dead on two counts: `Step_WaitForTrainer` still targeted `quest.trainer_greeting`,
  deleted during the Act I content replacement above, so `TutorialManager` could never advance past
  it (`QuestManager.QuestTurnedIn` for that id can never fire again); and the live
  `TutorialOverlayRoot` instance in `Bootstrap.unity` carried a manually-saved `m_IsActive: 0`
  override against the prefab's own `1` default, hiding the banner entirely regardless of
  progress. Fixed both: retargeted `Step_WaitForTrainer` to `quest.act1.new_journey` (Wigheard is
  now the "Trainer" NPC) and re-enabled `TutorialOverlayRoot`.
- Retargeting also exposed a design bug in `TutorialManager.Advance()`: on reaching a `WaitForQuest`
  step it used to call `QuestManager.TryAcceptQuest(target)`, auto-accepting a quest that has a real
  giver -- the exact anti-pattern already documented above for `TrainingAreaQuestFlow`, which would
  have left Wigheard showing no "!" marker at all. Removed that auto-accept call; the step now only
  waits for the player to go through the NPC's own dialogue themselves. That in turn meant the step
  could stall forever if the player happened to finish `new_journey` before an earlier, unrelated
  step (Sprint has no reason to happen before the player reaches Wigheard) caught up to
  `WaitForTrainer` -- `QuestTurnedIn` only fires forward and the moment would already be missed.
  Added a guard in `Advance()`: entering a `WaitForQuest` step whose target is already `Completed`
  skips straight past it instead of waiting on a signal that already happened. Verified by
  completing `new_journey` first, then firing Sprint -- the tutorial jumps straight from Sprint to
  `OpenInventory`, not stuck on `WaitForTrainer`.
- Added `Step_AttackDummy` (new `TutorialStepType.Attack` step, `tutorial.controls.attack_dummy`)
  after `Step_EquipItem` in `Tutorial_TutorialArea.asset`, per the owner's choice to keep this
  guidance in the non-gating Input Tutorial layer rather than as real quest objectives -- it never
  blocks or delays leaving for Cuthbert. No new scene content was needed: `Manequin_Training_1/2/3`
  already exist, active, under `Forest_MainMap/TrainingArea` near Wigheard (this step only needs
  `Player.PlayerAttacked`, a generic swing event, not an actual hit). Verified the full chain Move
  -> Sprint -> (skip, quest already done) -> OpenInventory -> EquipItem -> AttackDummy ->
  `IsCompleted: true` in one Play Mode pass, zero console errors.

Content Validation after all of the above: baseline count unchanged, no new errors (this validator
does not inspect `TutorialDefinition`/`TutorialStepDefinition` assets at all, which is why the
dangling `quest.trainer_greeting` reference above went uncaught).

Separately found and fixed in this session (unrelated to quest/tutorial logic, same "manually
edited and saved" category of bug): the Dev Debug toggle button (`DevPanel.prefab`'s
`DevToggleButton`) had its `anchoredPosition` overridden to `(523, -700)` in `Bootstrap.unity`,
placing it off-screen; restored to the prefab's authored `(-18, -142)` (just below the Minimap).


#### Follow-up — Act I guidance/completion pass — 2026-11-25

Owner request: finish Act I so a new player can go Quest 1 → 5 through real interaction, with the
Codex WIP (offer/turn-in directions, tracker/log/hint overlay, 0 G juice, New-Game farm config,
crafting unlock) reviewed and completed. Decisions taken inside existing contracts (no stable ID,
quest ID or save schema change — save stays V13):

- Quest-scoped shop allowance (`ShopStockEntry._questAllowanceId`) for Cuthbert's "my treat"
  juices: free, Purchase-event-producing, capped to the current Purchase objective's remaining
  count, never a sell-back price. Replaces the WIP's unconditional 0 G lines (an unlimited free
  item source).
- `QuestFarmSupply` replaces the WIP New-Game farm seeding: ripe starter crops + replant seeds when
  `quest.act1.back_to_fields` is accepted, seed-only top-up afterwards (wrong-order harvest, legacy
  save with an empty farm), always capped by the remaining objective need. FarmingCatalog reference
  on MapNhat `FarmingFeature` (was null: Continue dropped every saved crop) is now assigned.
- `QuestManager.TryTurnIn` clears tracking before completion events so a chained auto-accept is
  tracked.
- Smithing/Black Arts crafting gated by `quest.act1.ring_of_forge` / `quest.act1.far_from_your_kind`
  — explicit exception to the "tutorial chain does not gate crafting" principle, from the owner's
  Act I design ("Station is unlocked").
- Separate turn-in dialogues; offer lines no longer pre-narrate rewards.
- Tracker/QuestLog/TutorialOverlay refresh on GameState change (restore raises no events).

**Open — owner must decide before change (not implemented):**

1. *Fishing bait for Quest 3.* D-059 requires selected bait; New Game has 0 gold and no bait
   (InventorySeeder gives equipment + Carrot seeds only; Eggplant retired by D-120). Today the player must sell
   produce (e.g. to Eadric) and buy Worm Bait from Dunstan — the hint says so. Options: Oswin gives
   N Worm Bait on accepting Quest 3 (changes items the player holds), or keep the economy path.
2. *Delivering produce in 2-3.* Still a Talk; switching to consuming 15/15/15 items needs quantity,
   failure/recovery rules if the player ate or sold them.
3. *Ordered harvest.* Objectives stay strictly ordered (save contract); an "any order" flag would
   be friendlier but changes `QuestRuntimeState` semantics.
4. *Dev seeding on New Game.* `InventorySeeder._seedingEnabled = 1` in Bootstrap grants 2 extra
   Training Swords and 24 Carrot seeds before Quest 1 rewards — fine for QA, misleading for a real
   first play-through.
5. *Juice economy.* Resolved by the owner direction under Remaining NPC shop prices.

Verification and remaining limits: [TutorialAndQuestProgression.md](TutorialAndQuestProgression.md)
"Act I guidance and completion pass".

## D-119 — Items List content expansion (Accepted, owner 2026-10-21)

Latest owner-approved revision 2026-10-22 supersedes the preceding recipes: Fish Fillet (`item.material.fish_fillet`) is a stackable material sold by Gastronome; one selected fish instance of any existing species produces two fillets regardless of weight, via Gastronome crafting. Each species has a data-driven recipe; UI selects the individual instance by ID and displays weight. Harvest Stew = 2 Meat + 2 Carrot + 2 Mushroom + 2 Chillie. Trailrunner Fish Broth = 2 Fish Fillet + 2 Lemon + 2 Carrot + 2 Cucumber, offered/sold by Gastronome instead of Mixologist. Orchard Elixir = one each Lemon/Apple/Carrot/Grape Juice; each juice costs two matching produce for one juice. Existing output IDs/effects unchanged; no save schema change. Unknown prices/stations stay unset. Inventory exchange validates post-consumption capacity and commits once before notifications, with crafting reentrancy rejection. Owner authorized updating the live Resource Items sheet to match.

Owner revision 2026-10-22: keep Orchard Elixir unchanged; Harvest Stew uses 2 Meat + 2 Carrot + 1 Mushroom + 1 Chillie; Trailrunner Tonic display name becomes Trailrunner Fish Broth with 1 Sunscale Carp + 1 Lemon + 1 Carrot + 1 Chillie. This supersedes the four-produce-only ingredient choice below. Retain four ingredient types, existing stable IDs, output effects, NPC association and unset station/economy data. A carp ingredient means one fish instance, regardless of weight.

Owner approved SheetContentExpansion.md: 15%/35% Health/Mana potions with shared 10s cooldown; refresh-only food/drink buffs (special lifecycle policies deferred); 60s crops with single harvest; agent-selected four-produce recipes; stable IDs authorized, unknown economy/station/NPC left unconfigured. Preserve existing legacy mappings and ignore three incomplete fish rows. Non-equipment recipes may be exposed in dedicated Material/Consumable groups alongside the unchanged equipment groups, superseding D-043 restriction for this content expansion. No new save DTO for transient cooldown/buffs. DemoScene-first gates remain required.

## Branch integration — owner approved 2026-11-04

Merge upstream/main (556503653, including Duy PR #145) into SuperaAI (41cafd599).
Owner explicitly selected main's overlapping content configuration, retaining SuperaAI quest/skill
behavior. D-119 content is canonical for Grape/Lemon crops, seeds, produce, Meat and Carrot/Grape
Juice: use main's asset GUIDs, icons, yield, categories, use flags and pending economy settings.
Stable itemId/cropId values and save V13 remain unchanged. The earlier Act I placeholder variants
of those same assets are superseded; Act I quest IDs, dialogue and progression remain intact.
FarmingCatalog and Cuthbert stock retain main's complete lists. PlayerStat combines SuperaAI
skill catalog/mana/shield behavior with main's transient consumable buffs; regeneration keeps
SuperaAI's existing living-gameplay guard. DemoScene retains both branches' additions; MapDuy
is byte-identical to upstream/main. No new production placement or feature acceptance is implied.

Verification and limitations: see [Branch merge verification](BranchMergeVerification.md).

## D-120 — Retire 13 out-of-sheet ItemSO (Accepted, owner 2026-11-25)

Owner-approved: delete the 13 ItemSO that are not in the Items List sheet and replace every use with a
sheet item. **Supersedes the D-119 choice "Preserve Eggplant and its existing IDs"**: Eggplant seed,
produce and `crop.eggplant` are removed (owner decision).

| Retired stable ID | Replacement | Content change |
|---|---|---|
| `item.drink.water` | `item.drink.lemon_juice` | Removed from Cuthbert; Lemon Juice line/recipe (`Recipe_LemonJuice`) reused |
| `item.drink.ale` | `item.drink.apple_juice` | Removed from Cuthbert; Apple Juice line/recipe reused |
| `item.material.medicinal_leaf` | `item.material.health_herb` | `MedicinalHerb` resource node now drops Health Herb (node/prefab/IDs kept) |
| `item.material.plank` | `item.material.wood_log` | Cenhelm Plank recipe removed (owner chose the sheet/production Wood Log, not `item.material.wood`) |
| `item.consumable.health_potion` | `item.consumable.small_health_potion` | Cenhelm stock line re-pointed (20 G legacy line reused, owner-approved, Cenhelm only); Potion Supply objective/dialogue; Cenhelm recipe removed |
| `item.unique.ancient_relic` | `item.material.tanzanite` | DemoScene pickup `world.pickup.tutorial.relic.01` grants Tanzanite x1; persistentId kept |
| `item.quest.tutorial_badge` | `item.material.gold_bar` | Save-only (no live gameplay reference existed) |
| `item.food.bread` | `item.food.harvest_stew` | Oswin stock/recipe removed; Back to Oswin rewards Harvest Stew, Cast a Line rewards Trailrunner Fish Broth |
| `item.food.cheese` | `item.food.harvest_stew` | Oswin stock/recipe removed (Harvest Stew line reused, no duplicate) |
| `item.seed.eggplant` | `item.seed.carrot` | Eadric/Leofrun lines removed; New Game/Demo seed lists merged into Carrot Seeds |
| `item.crop.eggplant` | `item.crop.carrot` | Eadric lines removed; `crop.eggplant` → `crop.carrot` for planted plots |
| `item.consumable.potion_buff_defense` | `item.consumable.small_health_potion` | Agnes stock/recipe removed |
| `item.consumable.potion_buff_attack` | `item.consumable.small_mana_potion` | Agnes stock/recipe removed |

Deleted: the 13 ItemSO + metas; 8 recipes that produced them (`Recipe_Water/Ale/WoodPlank/HealthPotion/
Bread/Cheese/BuffPotionAttack/BuffPotionDefense`, also removed from `RecipeCatalog`); `Crop.Eggplant`
CropDefinition (removed from `FarmingCatalog`). Art/sprites/prefabs kept. Retained assets keep their
Unity IDs. Authoring stops recreating them: `FarmingAuthoring` (no Eggplant), `DemoResourceNodeAuthoring`
(loads Health Herb instead of creating Medicinal Leaf), `InventoryTabbedPrefabBuilder` (new paths).

**Save:** V13 → V14 (`SaveMigration.V13ToV14_RetireOutOfSheetItems`, map in
`SaveMigration.RetiredItemReplacements`/`RetiredCropReplacements`). In-place, per-slot ID rewrite of
inventory, equipment, quick bar, farm storage and planted crops; quantities, slot positions, gold,
plot IDs, planting timestamps, quest state/counters and world records unchanged; no merge/split (all
targets stack to 99 ≥ any retired item). Loading never writes the file; the next real save stores V14.

**Open for owner (not changed):** two "Wood Log" assets exist (`item.material.wood_log` production/sheet,
`item.material.wood` Phase-6 quest material used by Cenhelm stock, Potion Supply reward and the
remaining Cheese-less recipes); Cuthbert and Oswin now have no priced item outside quests (Lemon/Apple
Juice, Harvest Stew etc. still D-119 pending); a full inventory silently refuses quest turn-in rewards;
world records of DemoScene objects are dropped when saving from MapNhat (scene-scoped registry);
New Game seeding runs twice (Carrot Seeds 48). Verification: SaveAndWorldPersistence.md "V14".

### Farm shop assortment — owner direction

Leofrun's Buy tab offers the seven active crop seeds. Eadric's Buy tab offers the seven
harvest items from those crops. This supersedes the old Eadric Carrot/Carrot Seeds assortment.
Leofrun's existing produce buyback and Farm Storage dialogue remain available through their
existing configuration. Owner authorized setting the remaining farm shop prices, using the
existing Carrot and Carrot Seeds prices as anchors. The 14 seed and harvest ItemSOs now use
the approved-scope farm economy ranges in FarmingSystem.md. D-119 pending pricing continues
to apply to other unpriced content.

### NPC shop Buy price presentation — owner direction

The Buy list shows one concrete domain-generated unit quote per item for the open shop
session. Selection, quantity changes and confirmation use that quote. The next shop opening
may roll fresh prices from the authored ranges. This supersedes the Buy re-roll timing in D-042
for the shared shop UI. Quest allowance labels and server-side-equivalent domain validation
continue to apply, including a refreshed confirmation if the displayed quote goes stale.

### Remaining NPC shop prices — owner direction

The remaining standard Buy rows at Cuthbert and Oswin now have normal ItemSO prices.
Lemon Juice, Apple Juice and Orchard Elixir are priced alongside Meat, Fish Fillet,
Harvest Stew and Trailrunner Fish Broth. The owner also requested normal purchase prices for Act I Carrot/Grape Juice. This
supersedes their free quest allowance. Purchase objectives and counters retain their existing
IDs and order. Wigheard awards 140 G at A New Journey turn-in to cover the maximum gold cost
of five units of each juice. Prior completions do not replay the reward.

### Production quest gold — owner direction

Every production quest awards gold on completion. The Act I budget covers its mandatory
paid drinks and gives room for fishing retries. Editor-only debug quests keep their fixtures.
Save V15 adds a one-time wallet floor for older saves that had already passed Wigheard while
still depending on the free drink line. See TutorialAndQuestProgression and
SaveAndWorldPersistence for the reward schedule and migration.

### Agnes opens SkillPanel — owner direction

Agnes offers “Teach me a skill.” in her normal dialogue. The training outcome opens
GameplayMenuPage.Skills after the dialogue returns to Playing. This replaces the P
binding from D-116. Existing quest-specific dialogue and crafting gates keep their
own rules. Skill costs, loadout inputs and save data use the existing contracts.

### MapNhat–MapDuy world gates — owner approved

NorthExitToMapDuy loads MapDuy at the marked southern dirt road. The south exit returns
to the village just below its north exit. This activates D-064 and extends D-089 only for
these two world gates, including New Game and Continue. Travel preserves live persistent
managers and snapshots scene-owned world and farming state in memory before unloading.
Regular saves in MapDuy record its scene name for Continue. Travel does not write a slot.
The destination Player rebinds and reapplies the live equipment appearance, including weapon visibility.
Boss pillar policy is independent.

## Quick Bar assignment update (Accepted, 2026-11-25)

The owner requested unique Inventory/HUD bindings and clearing used-up items. This supersedes
the zero-quantity retention in D-028. Each owned item ID occupies one slot; reassigning moves it.
Depletion clears the binding and restore keeps the first owned assignment in slot order for legacy
duplicates. The four-slot save shape and D-117 use modes are preserved.

The owner requested a full ItemSO description pass on 2026-11-25. This supersedes the temporary description omission in D-065 and fills the Foot and Head entries left blank in the equipment sheet. Existing lore remains where it already describes the item.

## Chuẩn popup, đợt Inventory và Shop

Chủ dự án yêu cầu bắt đầu triển khai khung hiển thị 1600×900 trên hệ tham chiếu 1920×1080.
Đợt đầu cho phép co cả board cũ đồng đều trong safe area, giữ binding và bố cục con.
Giữ CanvasScaler hiện tại cho đến khi các UI phụ thuộc được chuyển. Chủ dự án thực hiện kiểm thử.

GameplayUIRoot and MainMenu now share the 1920×1080 Expand reference. A runtime compatibility
content root preserves existing HUD authoring units and sibling order. Full Map retains D-053.
Board art uses separately stretched surface and trim regions from the existing sprites.

Quest Log follow-up requested by the owner: expose the Tracker’s next offer in the current section, and group completed quests in a collapsed-by-default section. Category filters still apply to accepted and completed quests. The Tracker’s guidance offer stays visible regardless of filter.

Quest Tracker follow-up: only an accepted, tracked quest in Active or ReadyToTurnIn appears on
the HUD. Between accepted quests the next NPC offer remains in Quest Log with NEW.

HUD placement follow-up: restore the shared Minimap at the top right and move Quest Tracker to the middle-left. This supersedes the placement and Minimap removal of 2026-10-22.

D-053 follow-up (2026-11-26): Full Map uses its own top Canvas rather than moving the shared HUD in sibling order. Quest navigation arrows are suppressed while modal UI is visible.

D-044 visual follow-up (2026-11-26): at the owner’s request, Character Stats is rebuilt with the Inventory visual language. New frame art is textless. Existing Character menu input, PlayerStat and EquipmentManager ownership are preserved.

Character Stats visual follow-up (2026-11-26): the owner requested a stronger visual hierarchy.
Use the player's live pixel sprite, a new generated display alcove, and the existing Inventory
slot art. Equipment and statistics remain read-only in this window.

D-053 follow-up (owner requested, 2026-11-26): MapNhat switches Minimap and Full Map to live orthographic Cinemachine views of the XY tile plane. Other maps retain the snapshot implementation. MapNhat gameplay Brain excludes channels 14 and 15 so the map cameras cannot take over gameplay.

D-053 live map rollout: MapDuy, BossArena_Earth, BossArena_Water and BossArena_Wind use the same orthographic Cinemachine feeds as MapNhat. Each gameplay Brain excludes channels 14 and 15.

### Sprite nút đóng popup theo Full Map

Theo yêu cầu của chủ dự án, các CloseButton dạng biểu tượng dùng sprite `map_close_button_v1` của Full Map. Quy tắc này thay thế các lựa chọn sprite đóng cũ trong các quyết định giao diện. Mỗi popup định vị nút theo góc và khoảng đệm của chính khung đó. Hành vi nút và luồng đóng dùng binding hiện hữu.

Pause Menu dùng Resume hoặc Cancel (Esc) để tiếp tục gameplay. Theo yêu cầu của chủ dự án, khung Pause bỏ nút X.

### Quest 2-2 nhận từ Leofrun

Sau khi trả quest 2-1b cho Eadric, Leofrun trực tiếp mời nhận 2-2 tại nông trại. Khi chấp nhận, QuestFarmSupply ưu tiên trao hạt giống vào Inventory và dùng Farm Storage khi túi đầy. Giữ cây chín, mục tiêu và tiến độ đã lưu. Quest cấp vật tư này giữ quy tắc không được hủy để nhận lại.

### Act I onboarding update

Wigheard trao kiếm khi Accept. Trang bị kiếm chuyển quest sang ReadyToTurnIn. Trả quest cho Wigheard để nhận XP và mở hướng dẫn đến Cuthbert. Save đã hoàn thành giữ tiến độ. Cuthbert trao 140 G khi Accept. Tutorial hướng dẫn đến Cuthbert, Oswin, Eadric và Leofrun theo nhánh quest đã mở. Oswin và Eadric nhận trả quest sau bước hội thoại trước khi mở quest ở NPC kế tiếp. Leofrun cấp giống cho quest trồng trước, sau khi trồng đủ mới tự mở quest thu hoạch. V16 giữ các bộ đếm cũ và hoãn bộ đếm thu hoạch đến khi hoàn tất trồng.

### Act I progression through Merric and Agnes

Tutorial hướng dẫn từ sau thu hoạch đến Agnes. Quest trước bước rèn cấp 1.450 XP để người chơi đạt level 5. Merric trao 10 Gold Bars khi trả Quest 4, mở nhiệm vụ 4b. Rèn Brasstan Edge tại lò Merric cần kiếm khởi đầu và 10 Gold Bars. Sau khi rèn, người chơi trả 4b cho Merric rồi Tutorial chỉ đến Agnes. Agnes hướng dẫn chọn Teach me a skill trong hội thoại. V17 bù XP cho quest đã hoàn thành và bảo toàn tiến độ tại Merric và Agnes.

Loadout ẩn stack đã gán khỏi lưới Inventory; kéo về lưới bỏ gán và chuyển stack vào GridSlot được thả. Cây hiển thị tiến độ đến khi thu hoạch được, gồm 5 giây chờ sau dạng trưởng thành. Quest Agnes chỉ hoàn thành khi lựa chọn Teach me a skill mở Skills Panel thành công.

Thu hoạch đủ trong 2-2b thì Tutorial hướng dẫn trả quest cho Leofrun. Eadric chỉ mở 2-3a sau khi Leofrun nhận trả quest. Save cũ đã hoàn thành được giữ tiến độ.

Quest 2-2b tính thu hoạch theo bất kỳ thứ tự nào. Có đủ 15 nông sản trong Inventory cũng hoàn thành mục tiêu tương ứng. Save đang làm quest được đối chiếu khi tải. Trả quest cho Leofrun vẫn bắt buộc và không trừ nông sản.

Quest 2-2 tính trồng Cà rốt, Nho và Chanh theo bất kỳ thứ tự nào. Giữ bộ đếm cũ và ghi nhận các cây cùng loại còn trên ruộng để khôi phục tiến độ thiếu. Khi đủ cả ba loại, tự mở 2-2b.

Cập nhật D-089 theo yêu cầu chủ dự án. Mở tuyến MapDuy đến cả ba Boss Arena cho phiên có save. Trụ trở về ở các arena dẫn tới Ruined Temple trong MapDuy. Travel giữ session hiện tại và không tự ghi slot.

D-085 extends the existing Dash to MapDuy with the same input bindings, stamina cost, and cooldown.

MapDuy density trial uses fixed prefab placements along the farm routes. Ore and Tree placements have wide coverage. Its 198 resource nodes use stable IDs and the existing timed respawn definitions. Animals and ordinary enemies remain transient.

MapDuy density follow-up retains existing resources and adds 136 nodes with stable IDs. The scene registry contains 334 resources. Added points are spaced from other resources in their category and distributed along farm routes.

MapDuy resource, animal and enemy placements stay within the eight marked regions on the owner map. Existing prefab instance IDs and resource persistent IDs survive relocation. Tree density is increased inside the regions, with resource placement kept off the main dirt paths.

MapDuy’s approved spawn areas include the walkable lakeshore strip shown in the owner’s follow-up screenshot. Resource placements use clearance from decorative sprite bounds and preserve existing persistent IDs when relocated.

MapDuy concentrates five of six Boar and 37 ore veins in the northern Goblin clearing. Only existing spawn positions were moved, preserving resource IDs and map-wide counts.

Owner revision: the northern Goblin clearing is MapDuy’s primary mining area and the only Boar spawn area. It has 62 ore veins and all six Boar. The other approved regions retain 16 spread-out Copper, Iron and Gold veins, with Deer and Hare as their only animals. Relocated ore keeps its persistent ID. Fifty retired placements are removed from the scene registry and use the existing missing-object restore policy.

The approved grasslands west of the MapDuy lake have 24 additional harvestable trees and 18 additional collectables with new stable IDs and explicit registry entries.

The MapDuy lakeshore has 22 additional harvestable trees and 22 additional collectables (11 Health Plants and 11 Mana Plants). New instances have distinct persistent IDs and explicit registry entries.

Animated wildlife uses the shared enemy health bar presentation. Boar retains data-driven contact damage and applies it at the attack clip event after checking range.

Owner-approved MapDuy encounter bands are Slime/Hare 1–4, Goblin/Deer 4–7 and Ent/Boar 7–10. Actors roll once per spawn within their species band. Distance does not affect the roll. Encounter level is transient and scales base maximum HP and attack damage.

The two owner-marked western MapDuy clearings are approved spawn areas for harvestable trees, collectables, Deer and Hare. New resource placements have unique IDs and registry entries. Deer and Hare use the existing MapDuy level bands.

The eastern pond clearing retains 40 of its 61 harvestable trees. The 21 retired nodes were removed from the hierarchy and world registry. Their saved records follow the existing missing-object policy.

D-109 implemented 2026-11-26 (owner request for MapDuy: enemies and animals kept running into objects and getting stuck). Scope extended from ordinary enemies to wildlife. `PathGridBuilder` probes cells lazily with Physics2D instead of a load-time bake; static or Rigidbody-less non-trigger colliders on Default/Water/SkillWall block, dynamic and kinematic bodies never do. Actors go straight while a circle cast is clear and follow smoothed A* waypoints otherwise. They repath on target movement or when stuck, and give up instead of pushing into walls: patrol and wander pick a new point, chase returns home, and an unreachable home re-anchors home in place. Fleeing animals use local steering. Runtime only, with no save impact. Scenes without the `PathGrid` prefab keep legacy straight-line movement. Details: [EnemyPathfindingPlan.md](EnemyPathfindingPlan.md) §8.

Owner request 2026-11-26: the Ent enemy prefab is scaled 1.6× so it reads larger than the player. Its melee activation range is ×1.5 to match the scaled hitboxes. The health bar keeps its previous world size.

D-109 follow-up (2026-11-26): navigation now uses each actor's real collider box (`NavFootprint`) rather than a circle approximation, after the owner reported the scaled Ent stuck behind a tree. Melee and projectile enemy attacks require line of sight to the player. Details: [EnemyPathfindingPlan.md](EnemyPathfindingPlan.md) §8.1.

Owner request 2026-11-26, revised the same day to slightly shorter ranges: because MapDuy is large, ordinary enemies detect the player at 5 units and chase up to 12 from home, up from 3 and 5. Wildlife reaction and leash ranges are now data in `WildlifeDefinition`. Boar uses 5 and 12; Deer and Rabbit keep 4 and 8. A* budgets were raised. See [EnemyPathfindingPlan.md](EnemyPathfindingPlan.md) §8.2.

D-109 movement-feel pass (2026-11-26, owner approved "Do all 4"):
- The Ent's solid collider moves to its feet, and a full-body `Hurtbox` trigger is added.
- Enemy and wildlife movement gets velocity ramping, path look-ahead, crowd separation and 4-way facing hysteresis.
- Enemies need line of sight to detect and keep chasing, remember the last seen position for 3 s, and hold at attack range while an attack cools down.
- NavMesh (NavMeshPlus) was considered and deferred; it needs a new decision if adopted.

Details: [EnemyPathfindingPlan.md](EnemyPathfindingPlan.md) §8.3.

D-109 Ent beside-a-tree fix (2026-11-26):
- Melee enemies with directional hitboxes swing only when the hitbox overlaps the player's body, and otherwise walk to an attack slot.
- Enemies notice the player within 2.5 units without line of sight.
- `Goblin.controller` (Goblin and Ent) enters attacks through Any State, like the Slime controller, and RunAttack can return to Idle.
- An attack watchdog ends stuck attacks after 2.5 s.

Details: [EnemyPathfindingPlan.md](EnemyPathfindingPlan.md) §8.4.

## D-121 — Boss level bands and balance pass (Accepted, owner 2026-11-26)

Owner chose the "full plan" after a Play Mode test of all three arenas. Supersedes the HP/B values of
D-086 (Earth 2400/14), D-111 (Wind 2400/14) and D-112 (Water 3000/14) and the Earth P3 combo G of
`EarthBossCombatPlan.md` §5.

- **Why:** player Defense subtracts flat (`max(1, raw − Defense) × (1 − DR)`) and B=14 never scaled,
  so from level ~20 with gate gear (Defense ≈ 22) almost every boss hit dealt 1 damage. Before this
  pass no document named the level a boss is meant for.
- **Level bands (fight order):** Earth **Lv 10** → Wind **Lv 20** → Water **Lv 30** (Water stays the
  hardest, D-112). Reference player at the band with gate gear (EquipmentContent.md): Lv10 143 HP /
  Def 8.35 / Atk 22.5; Lv20 191 / 21.85 / 35.5; Lv30 249 / 40.35 / 53.5.
- **Rule:** a 1.0 B hit costs ≈ 12% of the reference player's HP after armor; HP is sized for 3–4 min
  at ~45% uptime.

| | Earth | Wind | Water |
|---|---|---|---|
| maxHealth | 2400 → **3000** | 2400 → **5000** | 3000 → **7800** |
| baseDamage B | 14 → **26** | 14 → **45** | 14 → **55** (×1.3 kept) |
| Other | Resonance bullet telegraph 0.5 → **0.7 s**; P3 combo G `Resonance→Slam→Slam` → **`SlamDouble→SpikeLanes→Slam`** (bug fix: two ultimates ran ~1 s apart) | — | Claw fan telegraph floor 0.5 → **0.65 s**; Shell Roll leg floor 0.45 → **0.6 s**; P3 recovery 1.3 → **1.8 s** |

Data in the three `BossDefinition` assets and mirrored in `Create*Defaults`; EditMode tests updated
(18/18 pass). Measurements: `BossCombatAudit.md` §9. Known side effect: low-multiplier hits
(≤ 0.5 B: feathers, Whirlpool ticks) become chip damage at the band because Defense is flat.

D-053 binding follow-up: Bootstrap remains the sole owner of the Minimap and M popup. The shared controllers resolve the loaded gameplay world independently of Bootstrap’s active-scene status.

D-089 presentation follow-up: Boss Teleport and Leave the Arena share the generated board, card and button artwork. Earth, Water and Wind reference the same Ruined Temple portrait for their MapDuy return destination. The one-card layout uses a 620×700 reference frame.

D-060 artwork follow-up: Farm Storage uses a thin walnut and gold outer board, separate Inventory grid frames, and the existing shared slot sprite. Transfers and storage capacity follow the existing D-060 rules.

D-047 readability follow-up: enlarge the shared bottom-anchored NPC dialogue target to 1240×478 and increase body, speaker and choice typography.

Knacker in MapDuy now owns the Slime, Bone and Bone Ash buy/sell lists and the existing Bone Ash recipe. The earlier unassigned NPC and station fields for Bone Ash are superseded.

The MapDuy Herbalist now trades the four Health/Mana potions and both herbs, and owns the four existing potion recipes. Herbalist trading extends the earlier Cenhelm-only Small Health Potion placement. Cenhelm retains the existing price.

The owner’s Slaughter Drops table supersedes the prior Slime quantity and default enemy EXP for Goblin and Ent. Shared enemy prefabs and wildlife definitions author the new fixed rewards and independent orb chances.

The owner approved a Heart Village safe zone with ordinary attacks limited to targeted training dummies in the training yard. Skills remain blocked throughout MapNhat.

The owner extended the Heart Village safe-zone rules to Shield block (D-118).

The owner approved Main Menu-only background music. Gameplay maps use their existing environmental SFX profiles.

## D-122 — Whole-game SFX re-sourced from Pixabay + missing SFX added (Accepted, owner 2026-11-27)

Owner request: replace every SFX with better-matching sounds from Pixabay, give bare hands and the sword different
sounds, and add sounds wherever a scene (all build scenes except DemoScene) is silent. Supersedes the *source* part of
D-103/D-104/D-111 (Freesound previews + `synth.py`); runtime, banks, ids and call sites of D-103 are unchanged.

- Source: Pixabay sound effects under the Pixabay Content License (game use, no attribution required; provenance kept
  in `CREDITS.md`). Search runs in a browser (pixabay.com refuses scripted requests); the build fetches the chosen files
  from `cdn.pixabay.com`. Catalog: `Tools/sfx/catalog_pixabay.py` (+ `px_settings.py`, `px.py`); the six Freesound/synth
  catalogs were removed. All 199 bank ids + the 7 legacy UI scene-group clips (rebuilt in place, same GUID) were
  replaced; bank rows were reset from the catalog (earlier per-row Inspector edits are overwritten).
- New ids and hooks (27): bare-hand swing/hit/crit vs sword (`PlayerCombat`, by equipped Weapon slot), training dummy
  wood hit, Shield raise + block (`PlayerShieldBlock`, `Player.TakeDamage`), Ent attack/hurt/death (`EnemySfx`),
  Deer/Boar/Rabbit hurt/death + Boar attack (`WildlifeSfx` from `WildlifeActor`), eat/drink/potion from the quick bar
  (`ConsumableUseHandler`), skill learned / skill assigned / skill not ready (`SkillPanelUI`,
  `SkillTestHarness`), bag sound for the Inventory page and paper sound for the Map page (`GameStateManager`), item
  discard (`InventoryDiscardConfirmUI`), loot drop (`ActorLootDrop`), Water-arena tide loop + "tide coming in"
  (`TideController`).
- Clips were chosen from title/tags/duration/popularity and checked by waveform/spectrogram, not by ear: the owner
  listens in game and reports ids to swap (one `P(...)` line each, rebuild that id).

Details: `SfxPipeline.md` §1b and §3.

D-122 follow-up (owner 2026-11-27, "đánh tay nghe kì, một số SFX quá to"): bare-hand swing/hit/crit replaced with short
dry punches aligned on the impact; every file is now normalised to a perceived-loudness tier (`Tools/sfx/px_loudness.py`,
frequent sounds quieter, rare event sounds on top) and all SfxBank row volumes were reset to 1.0. See `SfxPipeline.md` §1b.
Measured in game afterwards (AudioListener capture of all 210 sounds): no clipping, every id within 2 dB of its tier;
crowd sounds now cap at 2–3 voices and enemy/animal deaths have a 60 ms cooldown (6 simultaneous deaths measured +6 dB
before, 0 dB after).

D-122 follow-up 2 (owner 2026-11-27, "tiếng đánh tay không chưa chuẩn, SFX quái/thú chưa đủ"): the bare-hand set was
inconsistent (one swing was a flat hiss block, one a low rumble; hits mixed boomy and thin punches). Replaced with three
shaped swishes, one author's punch family (Punch 2/3/5/7) for hits and punch + body-thud mixes for crits. Enemies and
wildlife gained two reactions through `MobVoiceTimer`: `*_alert` when they spot the player (EnemyUniversal entering Chase
from Idle/Patrol/ReturnHome; wildlife entering its reaction range), max once per 4 s per actor, and rare `*_idle` voices
(every 8–16 s, only within 8 units of the player; rabbits have no idle). Deer death is now a bleat + body fall instead of
a stag mating call; ent/boar/rabbit/deer deaths got a second variant. New ids: `enemy.slime/goblin/ent_alert|idle`,
`wildlife.boar/deer_alert|idle`, `wildlife.rabbit_alert`. Generic (non-family) enemies stay silent for alert/idle.

## D-123 — Cutscene speech bubble sizing (Accepted, owner request 2026-11-27)

Owner screenshot: the IntroCutscene speech bubble (speaker + body) was too small to read next to the 48-PPU actors.
Only the bubble's size changed; dialogue text, timing, clip flips and the typewriter/advance flow are unchanged.

- Reference: ortho 8 at 1920×1080 = 67.5 screen px per world unit. Bubble = sprite `dialogbox_2` at 1 texel per screen
  px (507 px = 7.511 units wide, also the max line width). Speaker and body text = Digital Disco 32 px (0.474 unit),
  i.e. 2 screen px per font pixel (font grid is 16 px/em); body was 17.5 px (≈1.8× larger now).
- The bubble grows to fit: `ActorSpeechBubble` sets `_root` height from the wrapped body text (`_fitHeightToText`,
  `_minHeight` 144 px). `dialogbox_2` got 9-slice borders L/B/R/T 52/92/52/52 so only the straight middle band stretches;
  corners and tail keep their art. `_root` pivot moved to the tail tip (0.5, 0) and positions were recomputed so the
  tail tip stays where it was authored (CutsceneTimeline.md pitfall #8 still holds: no runtime offset).
- Checked in Play Mode: every intro line ≤3 lines, no overflow, longest line on screen. Only `IntroCutscene` uses the
  bubble. Details: `IntroCutscene.md` "Bong bóng thoại Gameplay Timeline".

Act I fishing guidance follow-up: use inventory possession of Worm Bait to select the tutorial hint and navigation target. Keep the five-fish objective and existing save IDs. Reserve screen space for the HUD when positioning off-screen direction arrows.

D-106 follow-up: align the Water Arena tide overlay to the walkable beach width and use a continuous foam edge at the gameplay water line. Enable continuous player collision and a Water-only containment fallback.

The owner named the Earth, Water and Wind bosses Runic Golem, Wryshell Warden and Galewing Sentinent. These are display names for the existing boss IDs and arena routes.

Display names approved by the owner: Heorte Village (MapNhat), Stiflungen Woods (MapDuy), The Cradle of Stone (Earth), The Drowned Expanse (Water), and The Tempest Spire (Wind). The protagonist is Frawand. Edyth is the Herbalist and Badda is the Knacker. Scene names and NPC IDs remain stable.

## D-124 — Footsteps and scene SFX wiring are identical in every playable map (Accepted, owner request 2026-11-29)

Owner report: MapDuy had no player footsteps while MapNhat did. Root cause (text audit of the scenes + profiles):

- Footsteps play from `PlayerAnimationEvent.PlayFootSteps` → `SoundFXManager.PlayFootSteps`: tile clip from
  `MapManager` → else the scene's `FallbackFootstepId` (from `SfxSceneProfile.fallbackFootstepId` via `SceneAmbience`)
  → else **silent**. `RockTileData` (the only `TileDataSO`) references 1089 tile assets that no longer exist, so no map
  ever gets a tile clip; footsteps come only from the profile fallback.
- MapNhat worked only because its profile was hand-edited on 2026-11-27 (`fallbackFootstepId: sfx.step.grass`) and
  `SoundFXManager` applied the walk/run gain only when `scene.name == "MapNhat"`. `SceneAmbienceInstaller` still
  planned an empty surface for MapNhat/MapDuy/DemoScene, so MapDuy (no `MapManager`, empty fallback) was silent.
  Boss arenas had stone/sand but at gain 1.0 instead of MapNhat's 0.62/0.82.
- Latent second bug: `SceneAmbience` restored "the id it replaced" on disable. Scene travel loads the incoming scene
  before unloading the outgoing one, so MapNhat → MapDuy (both grass) reset the surface to MapNhat's predecessor (empty).

Decision:
- Every playable map uses the same pipeline: `SoundFXManager` + `SoundFXLibrary` only from Bootstrap, one
  `SceneAmbience`, one `SfxSceneProfile` with a non-empty `fallbackFootstepId` (surface per map: MapNhat/MapDuy/DemoScene
  grass, Earth/Wind stone, Water sand — arena surfaces unchanged from D-103/D-122). No scene-name checks in audio code.
- Walk/run gain 0.62/0.82 (`SoundFXManager.WalkFootstepGain/RunFootstepGain`) in every map.
- An empty surface now means `SoundFXManager.DefaultFootstepId` (`sfx.step.grass`), never silence.
- `SceneAmbience` keeps a stack of enabled ambiences; the most recently enabled one owns the footstep surface and the
  scene mix (`SfxSceneMix.Current`).
- `SceneAmbienceInstaller` plans carry the surface for every map and fill an empty surface on existing profiles
  (tuned levels are kept).
- Guards: EditMode `SceneSfxWiringTests` (every enabled build scene with a Player except `IntroCutscene` must satisfy the
  above, footstep id must have clips; asserts MapNhat, MapDuy and every `SceneTravel.IsBossArena` scene are covered);
  PlayMode `SceneFootstepPlayModeTests` (default surface plays, same-surface and arena hand-over keep the incoming
  surface).
- Not changed: tile-based footstep data (`MapManager`/`TileDataSO`) stays as an optional per-tile override; repairing
  `RockTileData` is a separate content task. UI SFX were already shared (gameplay UI lives in Bootstrap).

## D-125 — Analytics: Firebase/GA4 via Measurement Protocol on PC/macOS (Accepted, owner 2026-11-29)

Context: the game ships mainly on Windows/macOS. The Firebase Unity SDK only sends Analytics/Crashlytics from
Android/iOS builds (desktop is a development-only preview), so installing the SDK would produce no data on PC. The owner
was offered Unity Gaming Services Analytics as the better desktop fit and chose to stay on Firebase.

Decision:
- Provider: the Google Analytics 4 property linked to the project's Firebase project, fed from the game through the
  **GA4 Measurement Protocol** (HTTPS) from a *Web* data stream (`measurement_id` + `api_secret`). No Firebase SDK package.
- Architecture: gameplay never calls analytics. `AnalyticsManager` (application scope, self-bootstrapped like
  `SettingsService`) owns one `IAnalyticsService` and `AnalyticsEventBridge`, which listens to existing domain events and
  rebinds to session-scoped managers on scene load. Providers: `FirebaseGa4AnalyticsService` (builds),
  `DebugLogAnalyticsService` (Editor by default), `NullAnalyticsService` (no consent / not configured / tests). A future
  mobile build adds a Firebase SDK service without touching gameplay.
- Data-driven: event and parameter names live only in `AnalyticsEventIds`; `AnalyticsEventValidator` enforces GA4
  naming limits and reserved names, and an EditMode test validates the whole catalog.
- Offline-safe: events are queued to `persistentDataPath/analytics_queue.json` (max 1000, events older than 72 h are
  dropped) and sent in batches of ≤25. Analytics failures never affect gameplay, save or progression.
- Privacy: anonymous random `client_id` in PlayerPrefs, no player name or personal data. Consent is stored in
  PlayerPrefs (`Analytics_Consent`); with `requireExplicitConsent` nothing is sent or queued until the player grants it.
  `SetConsent(false)` stops collection and clears the queue.
- Restore-time domain events (`GameSessionManager.IsRestoring`) and debug quests are never tracked.
- Accepted trade-offs: no Crashlytics on desktop (crash reporting = separate later decision, Sentry recommended); the
  `api_secret` ships inside the build, so data can be spoofed (acceptable for an offline game, filter anomalies);
  reports are read in Google Analytics 4, not the app-style Firebase Analytics dashboard.
- Open before release: consent popup on first launch + Settings toggle (UI), credentials filled in
  `Resources/Analytics/AnalyticsSettings.asset`, gameplay event wave 2 (boss, economy, fishing/farming, skill, save).

**Revision v2 (owner 2026-11-30):** wave 1 was judged too thin for UA/Marketing. Tracking plan v2 replaces it:
- GA4 recommended names where they exist (`tutorial_begin/complete`, `level_up`, `level_start/level_end` for boss
  fights, `earn/spend_virtual_currency`); `game_launch` → `session_begin`, `tutorial_step_begin` → `tutorial_step`.
- `AnalyticsContext` appends `player_level`, `total_play_minutes`, `session_count`, `days_since_install`,
  `scene_name`, `area_id`, `main_quest_stage`, `build_version`, `store` to every event.
- Device-level cohort state (`AnalyticsDeviceState`, PlayerPrefs; in-memory in Editor log-only mode): install date/ISO
  week, session count and gap, first-touch `utm_source`/`utm_campaign` from the command line, one-shot milestones and
  feature first use, boss attempts and distinct defeats. Store = `steam` when Steam launched the game, else
  `AnalyticsSettings.storeChannel`.
- New domain events (no analytics calls in gameplay code): `EconomyDomainEvents` (gold earned/spent with source/sink,
  item sold), `BossDomainEvents` (encounter started/won), `PlayerStat.Died`, `SkillProgressionState.Learned/SkillEquipped`,
  `TutorialManager.CurrentStepIndex`; `InventoryManager.AddGold/SpendGold` take an optional source/sink id.
- Attribution on PC: store-page campaigns are measured in Steamworks UTM Analytics; the game only reports quality by
  cohort/source/store.

Details and the full event table: [Analytics Tracking](AnalyticsTracking.md).

## D-126 — Full screen fills the display (Accepted, owner 2026-11-30)

Full screen always uses the main display's native resolution, at launch and when toggled in Settings, so a resolution
saved by an earlier run can no longer letterbox the game. Switching to windowed mode uses a 16:9 window at 80% of the
display. `SettingsService` owns this; no setting key or save data changes. The app is named Orynthals with
`Assets/Icons/GameIcon.png`; the product-name change moves `persistentDataPath`, so older `ProjectGame2D` saves are
not read by the new build. UI on 16:10 and ultrawide displays still needs a manual check.

Owner follow-up 2026-11-30: on macOS the notch strip is excluded (3456x2160 of 3456x2234), because rendering the full
panel left bars on both sides. Windows keeps the native resolution, which is 1920x1080 on a Full HD display. The cutscene
Skip Scene button is anchored to the corner, and intro videos fill the screen without stretching.

## D-127 — Act II "Heorte Quest Flow II" (Accepted, owner 2026-11-30)

Four quests continue from `quest.act1.far_from_your_kind`: `quest.act2.first_steps` (Cenhelm),
`quest.act2.steel_supplies` (Wigheard), `quest.act2.bitter_sweet` (Edyth, 5 Small Health Potions) and
`quest.act2.for_what_remains` (Badda, buy 10 Leather). New quest IDs only; the save version stays 18.

- Owner choices: the Game Encyclopedia is a note opened by a dialogue choice at Wigheard once Quest 1-2 is accepted; reading it completes that quest. Agnes requires
  a separate hand-in conversation before Act II starts. Edyth's and
  Badda's stations stay open as before, so "unlocked" is narrative. Badda supplies 240 G on accept (10 x 24 G maximum
  quote); that quest cannot be abandoned, so the gold is granted once.
- Stiflungen Woods is not gated: Edyth and Badda live there, so it must be reachable before Quest 1-4.
- Badda also buys and sells Leather and Meat at their existing ItemSO prices. Slime and Bone Ash stay.
- Superseded by D-129: Cenhelm no longer has a side quest or shop.
- `DialogueChoiceDefinition` can require an accepted quest. `QuestNpcInteractionUI` creates its marker when none is
  authored. `QuestNpcRouteMarker` on MapNhat's north exit points navigation at Edyth and Badda from the village.
- `GameEncyclopediaUI` uses owner-approved board, tab, close, and divider sprites from
  `Assets/Resources/UI/Encyclopedia/LightFantasy/`; Act I completion uses its dedicated popup board and button in
  `Assets/Resources/UI/ActCompletion/`. Tabs and the OK button are drawn as Simple images (9-slice borders are taller
  than the controls); the open page uses `encyclopedia_tab_selected_v2`, and the body has a scrollbar. The owner note
  text remains in
  `Assets/Game/Encyclopedia/GameEncyclopedia.asset`. Its gathering values are implemented by D-128.

## D-128 — Gathering matches the Game Encyclopedia (Accepted, owner 2026-11-30)

`ResourceNodeDefinition` gains `_experienceReward`. Ore and trees award 10 EXP per harvested node, ore has a 5% roll for
1–2 gems, and trees drop 2–3 Wood Log, superseding the exact three. "Per conduction" is read as per fully harvested node,
not per hit. No save change. Values: [Resource Content](ResourceContent.md).

## D-129 — Cenhelm side content removed, chapter ending added (Accepted, owner 2026-11-30)

- Removed `quest.side.potion_supply.001`, its two dialogues and `shop.town.general` (Cenhelm's General Store). Saves that
  hold the quest drop it on restore with the existing unknown-quest warning; items and gold are kept. Small Health Potion
  stays on sale at Edyth. `item.material.wood` has no remaining shop or quest source.
- `quest.act2.road_ahead` (1-5): Badda sends the player to Wigheard, who sends them to explore Stiflungen Woods.
- `QuestDefinition.CompletionMessage` shows a centred popup after live completion; the last quest uses
  "Act I Completed!!!". Restoring a save never repeats it.
- MapDuy gains `QuestDirectionIndicator`, its overlay, and a `QuestNpcRouteMarker` on the south exit for village NPCs.

## D-130 — EXP text, Slime2 reach, God Mode toggle (Accepted, owner 2026-12-01)

- Kills (enemies, wildlife) and fully harvested resource nodes grant EXP through `ExperiencePopup.Grant`, which shows
  "+N EXP" rising from the source. Amounts are unchanged. Quest and debug EXP show no text. Follows the Play Mode-only
  rule of the shared damage number.
- Melee swings start only when the hitbox really overlaps the player's body (0.04 inset instead of 0.05 padding), for
  every enemy with directional hitboxes. Slime2 Left/Right/Up hitboxes now reach past its solid body, which used to push
  the player out of range. Damage values are unchanged; the side and top attacks can now land.
- The Dev Panel God Mode toggle always shows the current player's state. God Mode still resets on map change (D-054).
