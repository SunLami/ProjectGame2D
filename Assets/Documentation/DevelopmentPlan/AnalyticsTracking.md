# Analytics Tracking Plan (D-125, v2)

Trạng thái: **Tracking plan v2 đã triển khai 2026-11-30.** Event được gửi vào GA4 qua Measurement Protocol, vào
property liên kết với Firebase project. Chưa điền credential và chưa có UI consent.

Đây là tài liệu nguồn chuẩn cho đội UA/Marketing và cho dev: mỗi event ghi rõ câu hỏi nó trả lời, param và nơi phát.

## 1. Vì sao không dùng Firebase SDK

Game phát hành chủ yếu trên Windows/macOS. Firebase Unity SDK chỉ gửi Analytics/Crashlytics từ Android/iOS; bản desktop
chỉ để phát triển. Vì vậy game gửi event vào **property GA4 liên kết với Firebase project** qua
**GA4 Measurement Protocol** (HTTPS). Không cài package Firebase. Nếu sau này có bản mobile, chỉ cần thêm một
`IAnalyticsService` dùng Firebase SDK.

## 2. Câu hỏi UA → KPI → event

| Câu hỏi của UA | KPI | Event chính |
|---|---|---|
| Nguồn/cohort nào giữ chân tốt? | Retention D1/D7/D30 theo `install_cohort_week`, `acquisition_source`, `store` | `session_begin` + user properties |
| Người chơi rời FTUE ở bước nào? | Funnel từng bước, thời gian mỗi bước | `tutorial_begin` → `tutorial_step` → `tutorial_complete` |
| Core loop có giữ chân không? | Tốc độ lên level, quest hoàn thành/bỏ | `level_up`, `quest_accept/complete/abandon`, `milestone_reached` |
| Độ khó có hợp lý không? | Win rate boss, số lần thử, thời lượng, điểm chết | `level_start`, `level_end`, `player_death` |
| Kinh tế có cân không? | Nguồn/đích vàng, giá trị mua/bán | `earn_virtual_currency`, `spend_virtual_currency`, `shop_purchase`, `shop_sell`, `craft_item`, `resource_gather` |
| Feature nào được dùng? | Tỷ lệ adoption, thời điểm dùng lần đầu | `feature_first_use`, `fish_caught`, `crop_harvest`, `skill_learn`, `skill_equip` |
| Người chơi có quay lại không, dừng ở đâu? | Khoảng cách giữa phiên, thời lượng phiên, hoạt động cuối | `session_begin.hours_since_last_session`, `game_quit.session_minutes/last_activity` |
| Lỗi kỹ thuật có làm mất người chơi? | Thời gian load, FPS, lỗi save/load | `scene_load_time`, `performance_sample`, `save_failed`, `load_failed`, `game_saved` |

## 3. Context có trên mọi event

`AnalyticsContext` tự gắn vào mọi event. Nếu event đã có cùng param thì giữ giá trị của event.

| Param | Ý nghĩa |
|---|---|
| `player_level` | Level hiện tại (khi có Player) |
| `total_play_minutes` | Tổng thời gian chơi của save đang chơi |
| `session_count` | Phiên thứ mấy trên máy này |
| `days_since_install` | Số ngày kể từ lần mở đầu tiên |
| `scene_name`, `area_id` | Vị trí hiện tại (area xoá khi về MainMenu) |
| `main_quest_stage` | Số main quest đã hoàn thành |
| `build_version`, `store` | `Application.version`; `steam` (tự nhận khi Steam khởi chạy) hoặc `storeChannel` của build |

## 4. Danh sách event

GA4 recommended = tên chuẩn GA4, có báo cáo dựng sẵn.

| Event | Param riêng | Nguồn (domain event) |
|---|---|---|
| `session_begin` | `first_launch`, `hours_since_last_session` | `AnalyticsManager` khi được phép track |
| `game_quit` | `session_minutes`, `last_activity` | `OnApplicationQuit` |
| `scene_enter` | `scene_name` | `SceneManager.sceneLoaded` |
| `game_start` | `session_kind` (new_game/continue/development), `slot_id`, `total_play_minutes` | `GameSessionManager.SessionChanged` (Save As không tính) |
| `tutorial_begin` ★ | `step_id`, `step_index`=0 | New Game bind `TutorialManager` ở bước 0 |
| `tutorial_step` | `step_index`, `step_id`, `seconds_on_step` (của bước trước) | `TutorialManager.OnStepChanged` |
| `tutorial_complete` ★ | `seconds_on_step` | `TutorialManager.OnTutorialCompleted` |
| `quest_accept` | `quest_id`, `quest_type` (main/tutorial/side/daily) | `QuestManager.QuestAccepted` |
| `quest_complete` | `quest_id`, `quest_type`, `minutes_since_accept` (nếu nhận trong phiên) | `QuestManager.QuestCompleted` |
| `quest_abandon` | `quest_id`, `quest_type` | `QuestManager.QuestAbandoned` |
| `main_quest_unlock` | — | `QuestManager.MainQuestUnlocked` |
| `area_enter` | `area_id` | `AreaTriggerZone.PlayerEnteredArea` |
| `level_up` ★ | `level`, `character` | `PlayerStat.OnLevelUp` |
| `milestone_reached` | `milestone` | Một lần mỗi máy, xem §5 |
| `level_start` ★ | `level_name` (= boss id), `attempt_number` | `BossDomainEvents.EncounterStarted` (BossArenaController) |
| `level_end` ★ | `level_name`, `success`, `result` (win/death/left/restarted), `attempt_number`, `duration_seconds` | Boss chết, Player chết, đổi scene giữa trận |
| `player_death` | `cause` (`boss:<id>` hoặc `combat`) | `PlayerStat.Died` |
| `earn_virtual_currency` ★ | `virtual_currency_name`=gold, `value`, `source` | `EconomyDomainEvents.GoldEarned` |
| `spend_virtual_currency` ★ | `virtual_currency_name`, `value`, `source`, `item_name` | `EconomyDomainEvents.GoldSpent` |
| `shop_purchase` | `item_id`, `quantity`, `shop_id` | `QuestDomainEvents.ItemPurchased` |
| `shop_sell` | `item_id`, `quantity`, `value`, `shop_id` | `EconomyDomainEvents.ItemSold` |
| `craft_item` | `item_id`, `quantity`, `station` | `QuestDomainEvents.ItemCrafted` |
| `resource_gather` | `item_id`, `quantity` | `QuestDomainEvents.ResourceGathered` |
| `feature_first_use` | `feature` (fishing/farming/crafting/shop/skills/boss_fight/gathering) | Lần đầu mỗi máy |
| `fish_caught` | `fish_id` | `QuestDomainEvents.FishCaught` |
| `crop_harvest` | `crop_id`, `quantity` | `FarmingDomainEvents.CropHarvested` |
| `skill_learn` | `skill_id` | `SkillProgressionState.Learned` |
| `skill_equip` | `skill_id`, `slot` | `SkillProgressionState.SkillEquipped` |
| `scene_load_time` | `scene_name` (scene đích), `load_ms` | `GameStateManager` Loading → state khác |
| `game_saved` | `slot_id` | `GameplaySessionController.OnSaveSucceeded` |
| `save_failed` / `load_failed` | `reason` | `GameplaySessionController.OnOperationFailed` (bỏ qua AlreadyBusy/NoActiveSession/InvalidSlot) |
| `performance_sample` | `fps_bucket` (lt_20/20_30/30_45/45_60/60_plus), `avg_fps` | Mỗi 5 phút khi Playing |

Nguồn vàng (`source`): `enemy_kill`, `quest_reward`, `quest_supplies`, `shop_sell`, `debug`, `unknown`. Đích tiêu
vàng: `shop_purchase`, hoặc giá trị truyền vào `InventoryManager.SpendGold(amount, sink, itemId)`. Feature mới tiêu
vàng phải truyền `sink`.

## 5. Milestone (key events trong GA4)

`tutorial_done`, `first_quest_complete`, `main_quest_unlocked`, `first_boss_win`, `all_bosses_defeated`
(`AnalyticsEventIds.TotalBossCount` = 3), `level_5`, `level_10`, `level_20`, `level_30`. Mỗi milestone chỉ ghi một
lần trên mỗi máy.

## 6. User properties

`platform`, `game_version`, `store`, `install_date` (yyyy-MM-dd), `install_cohort_week` (ISO, ví dụ `2026-W49`),
`acquisition_source`, `acquisition_campaign`, `player_level`, `highest_level`, `bosses_defeated`, `session_kind`.

## 7. Attribution trên PC

- Steam không có SDK attribution như AppsFlyer/Adjust. Campaign dẫn tới **trang Steam** được đo bằng
  **Steamworks UTM Analytics** (lượt xem, wishlist, mua), nằm ngoài game.
- Trong game, nguồn cài được lấy theo **first-touch** từ dòng lệnh khi launcher/shortcut/link tải truyền vào:
  `Game.exe -utm_source=youtube -utm_campaign=launch_trailer` (hỗ trợ `--utm_source=x` và `-utm_source x`). Chỉ giá
  trị đầu tiên được giữ. Không có thì là `unknown` / `none`.
- Ghép hai nguồn theo thời gian campaign: Steamworks cho lượng người vào, GA4 cho chất lượng (retention, funnel,
  độ khó) theo `install_cohort_week` và `store`.

## 8. Kiến trúc

```text
Domain events (GameSession, GameState, Tutorial, Quest, PlayerStat, Skills, Boss, Economy, Farming, Area, Scene)
        ↓ subscribe (gameplay code không gọi analytics)
AnalyticsEventBridge   — nơi duy nhất map domain event → AnalyticsEventIds
        ↓
AnalyticsManager       — application scope, tự bootstrap; gắn AnalyticsContext vào mọi event
        ↓
IAnalyticsService      — FirebaseGa4 (build) / DebugLog (Editor) / Null (chưa cấu hình hoặc chưa consent)
```

| File (`Assets/Scripts/Analytics/`) | Vai trò |
|---|---|
| `AnalyticsEventIds.cs` | Catalog event/param/user property/milestone/feature — nguồn chuẩn duy nhất |
| `AnalyticsContext.cs` | Context chung, merge không trùng key |
| `AnalyticsDeviceState.cs` | Ngày cài, số phiên, khoảng cách phiên, first-touch, one-shot, số lần thử boss, boss đã hạ |
| `AnalyticsAcquisition.cs` | Đọc `utm_source`/`utm_campaign` từ dòng lệnh |
| `AnalyticsEventBridge.cs` | Binding domain event |
| `AnalyticsEventValidator.cs` | Giới hạn GA4 (tên ≤40, ≤25 param kể cả 3 param service, chuỗi ≤100, user property 24/36, tên reserved) |
| `FirebaseGa4AnalyticsService.cs`, `AnalyticsQueue.cs`, `AnalyticsTransport.cs` | Gửi batch ≤25, queue offline ≤1000, bỏ event >72 h, retry |
| `AnalyticsConsent.cs`, `AnalyticsSettings.cs` | Consent, client id ẩn danh, credential, `storeChannel` |

Domain event mới phục vụ v2: `EconomyDomainEvents` (Economy/), `BossDomainEvents` (Boss/), `PlayerStat.Died`,
`SkillProgressionState.Learned/SkillEquipped`, `TutorialManager.CurrentStepIndex`, tham số `source`/`sink` cho
`InventoryManager.AddGold/SpendGold`.

Quy tắc:
- Thêm event: tên vào `AnalyticsEventIds` → handler trong bridge nghe domain event → test → cập nhật bảng §4.
- Event khi `GameSessionManager.IsRestoring` và quest debug không được track.
- Analytics lỗi không ảnh hưởng gameplay, save hay progression.
- Không gửi tên người chơi hay dữ liệu cá nhân.
- Trạng thái theo máy (ngày cài, số phiên, milestone) lưu ở PlayerPrefs, không nằm trong save slot. Ở Editor chế độ
  chỉ log, các bộ đếm này nằm trong bộ nhớ để Play/test không làm bẩn PlayerPrefs.

## 9. Consent và chế độ chạy

| Môi trường | Provider |
|---|---|
| Editor, `Send From Editor` tắt (mặc định) | DebugLog — xem event trong Console |
| Editor, `Send From Editor` bật | GA4 với `debug_mode` (GA4 DebugView); `Editor Assumes Consent` cho test trước khi có UI |
| Build chưa điền credential | Null |
| Build, `Require Explicit Consent` bật, chưa đồng ý | Null — không gửi, không lưu queue, không đếm phiên |
| Build, đã đồng ý | GA4 (`debug_mode` tự bật ở development build) |

`AnalyticsManager.Instance.SetConsent(false)` xoá queue local, xoá client id và dừng thu thập.

## 10. Thiết lập GA4 cho đội UA

**Trạng thái 2026-11-30 (đã làm):** Firebase project `orynthals` → GA4 account/property `Orynthals` (location Vietnam),
Web stream `Orynthals PC` (`G-SRLTBYH7BJ`, enhanced measurement tắt), Measurement Protocol API secret `unity-game`
(giá trị chỉ nằm trong `AnalyticsSettings.asset`). Data retention event + user = 14 tháng. Đã tạo 16 custom dimension
event-scoped, 5 user-scoped và 9 custom metric như mục 2 bên dưới (đơn vị: Seconds cho `seconds_on_step`,
`duration_seconds`; Milliseconds cho `load_ms`; Minutes cho `session_minutes`, `minutes_since_accept`,
`total_play_minutes`; Standard cho phần còn lại). GA4 từ chối `session_number` (tên dành riêng) nên context dùng
`session_count`; validator chặn các tên reserved này. Key events chưa đánh dấu (cần event về trước).

1. Firebase console → bật Google Analytics. GA4 → Admin → Data streams → **Web** → copy **Measurement ID**, tạo
   **Measurement Protocol API secret**, điền vào `Assets/Resources/Analytics/AnalyticsSettings.asset` (đặt
   `storeChannel` theo build: `steam`, `itch`, `direct`).
2. **Custom dimensions** (event-scoped): `scene_name`, `area_id`, `quest_id`, `quest_type`, `step_id`, `step_index`,
   `level_name`, `result`, `cause`, `source`, `item_id`, `feature`, `milestone`, `session_kind`, `store`,
   `fps_bucket`. **Custom metrics**: `seconds_on_step`, `duration_seconds`, `attempt_number`, `load_ms`,
   `session_minutes`, `minutes_since_accept`, `total_play_minutes`, `days_since_install`, `session_count`.
   **User-scoped**: `install_cohort_week`, `acquisition_source`, `acquisition_campaign`, `highest_level`,
   `bosses_defeated`.
3. **Key events**: `tutorial_complete`, `milestone_reached` (lọc `first_boss_win`, `main_quest_unlocked`).
4. **Explorations** đề xuất:
   - Funnel: `session_begin(first_launch=1)` → `game_start(new_game)` → `tutorial_complete` → `quest_complete` →
     `level_end(success=1)` → `milestone_reached(main_quest_unlocked)`.
   - Funnel FTUE theo `step_index`, kèm trung bình `seconds_on_step`.
   - Cohort retention theo `install_cohort_week`, chia theo `acquisition_source`/`store`.
   - Bảng độ khó: `level_end` theo `level_name` × `success`, trung bình `attempt_number`, `duration_seconds`.
   - Bảng kinh tế: tổng `value` của earn/spend theo `source`.
5. Test: bật `Send From Editor`, Play, mở GA4 → Admin → DebugView.

## 11. Giới hạn đã biết

- `tutorial_begin` chỉ phát khi New Game bind tutorial ở bước 0. Save tải lại giữa tutorial chỉ có `tutorial_step`.
- `minutes_since_accept` chỉ có khi quest được nhận và hoàn thành trong cùng một phiên.
- Nếu Player chết, hồi sinh và sau đó hạ boss mà trận không bắt đầu lại, `level_end(win)` có `attempt_number`=0.
- Không track từng con quái bị hạ (quá nhiều event); vàng từ quái nằm trong `earn_virtual_currency(source=enemy_kill)`.
- Bộ đếm theo máy (ngày cài, số phiên) bắt đầu từ lúc người chơi đồng ý tracking, không phải lúc cài thật.

## 12. Còn lại

- [ ] Popup consent lần chạy đầu + toggle trong Settings (gọi `SetConsent`).
- [ ] Điền credential; tạo custom dimensions/explorations như §10.
- [ ] Crash reporting desktop (quyết định riêng; đề xuất Sentry).
- [ ] Đo thật trên bản build Windows/macOS và Steam.

## 13. Kiểm chứng

- EditMode `AnalyticsCoreTests` + `AnalyticsV2EditModeTests`: catalog, validator, payload, batch/queue/retry, context
  merge và giới hạn param, ngày cài/cohort tuần/khoảng cách phiên, one-shot, số lần thử boss, first-touch, FPS bucket.
- PlayMode `AnalyticsEventBridgePlayModeTests`: game_start new/continue, Save As, area + restore guard, vàng earn/spend
  (kể cả qua `InventoryManager`), boss win/death, feature first use, last activity, scene load time, xoá area khi kết
  thúc phiên, Dispose.
- Play Mode thật (2026-11-30): đã thấy trong Console các event session_begin, scene_enter, scene_load_time (scene đích
  đúng), game_start, earn/spend_virtual_currency, level_start/level_end, player_death, level_up, fish_caught,
  feature_first_use, milestone_reached, mỗi event có đủ context.
