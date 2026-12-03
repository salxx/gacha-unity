# Training & Squad Autobattler Gacha - Game Design Document (GDD)

---

## 1. Executive Summary & Vision

### 1.1 High Concept
A cross-era hero collector and tactical squad auto-battler built around a deep roguelite **Training Mode** (inspired by *Umamusume*). Players pull Characters and Support Cards, train their roster through multi-turn story/stat events bolstered by Support Cards, and deploy finished Veteran builds into PvE autobattles against eldritch abominations and monstrous threats.

### 1.2 Creative Universe
- **Timeless & Genre-Defying**: The setting merges historical, fantastical, and futuristic eras without fixed boundaries.
- **Eclectic Cast Archetypes**: Sword duelists, arcane spellweavers, western gunslingers, pirate corsairs, cybernetic paladins, and tactical modern marksmen coexist within the same world.
- **Flavorful Naming**:
  - **Characters**: Tactical, evocative codenames/titles (e.g., *Lonesome Sniper*, *Frontline Vanguard*, *Celestial Spellweaver*, *Highnoon Gunslinger*, *Dread Corsair*).
  - **Support Cards (SC)**: Tactical scenarios, tactical doctrine, and event cards (e.g., *Pre-emptive Ambush*, *Tactical Reconnaissance*, *Forbidden Grimoire Study*, *Momentum Unleashed*).
- **The Adversaries**: PvE campaigns and challenge raids pit player teams against horrifying abominations, corrupted beasts, and monstrous colossal titans.

### 1.3 Core Pillars
1. **Dual Gacha Banners**: Dedicated banner pulls for **Characters** and **Support Cards (SC)**.
2. **Deep Roguelite Training Mode**: Characters run through event-driven training cycles where equipped Support Cards grant unique event triggers, skill acquisitions, and permanent stat boosts.
3. **Character Star Ascensions (1★ to 5★)**: Base characters are pulled at 1★, 2★, or 3★ and can all be upgraded up to 5★ using duplicate pulls / character shards.
4. **Support Card Level Progression**: Support cards do not ascend stars, but possess levels starting at Lv. 1 up to maximum level caps (Lv. 30 for Common/Tier 1, Lv. 40 for Rare/Tier 2, Lv. 50 for Super Rare/Tier 3) upgradable via in-game currencies.
5. **Squad PvE Auto-Battler**: Trained characters lock in final stat scores and skills to form synergistic squads combating monstrous bosses and wave-based threats.
6. **Backend-Authoritative RNG & State**: Secure server-side validation for banner selections, drop probabilities, and pity offsets.

---

## 2. Core Game Loops

### 2.1 Primary Game Loop
```
[Dual Gacha Pulls (Characters & SC)] 
   ➔ [Ascend Characters via Duplicates (up to 5★) / Level Up Support Cards (up to Lv.30/40/50)]
   ➔ [Equip Support Card Deck & Select Trainee Character] 
   ➔ [Enter Training Mode: Events, Stat Choices, Skill Unlocks] 
   ➔ [Graduate Character with Final Rating & Build] 
   ➔ [Form Squad & Battle in PvE Auto-Battler vs. Abominations] 
   ➔ [Earn Gacha Tokens & Training / Leveling Currencies]
```

### 2.2 Dual Banner System
- **Character Banner (`target=character`)**: Unlocks base characters for initiation into Training Mode.
- **Support Card Banner (`target=support_card`)**: Unlocks Support Cards with passive skill arrays and training event triggers.

---

## 3. Entity & Item Architecture

### 3.1 Tier Scoring Representation (1-based Integer)
All catalog entries and gacha pull returns use an integer `tier` value (`1`, `2`, `3`):
- `tier: 1` ➔ Rare / 1-Star (`1★` / `R`)
- `tier: 2` ➔ Super Rare / 2-Star (`2★` / `SR`)
- `tier: 3` ➔ SSR / 3-Star (`3★` / `SSR`)

*Note: The display naming (Stars `1★`-`5★` or Rarity tags `R`/`SR`/`SSR`) is handled on the Frontend based on the item type and integer tier.*

### 3.2 Characters
- Base entity required to enter Training Mode.
- Initial pull tier is `1` (1★), `2` (2★), or `3` (3★).
- **Ascension System**: All characters can be upgraded up to **5★** (5 Stars) by spending duplicate pulls / shards of that character (akin to *Umamusume*).
- Character ascension costs are 50, 100, 200, and 500 character shards for the 1★→2★, 2★→3★, 3★→4★, and 4★→5★ upgrades respectively.
- Base schema contains `base_traits` (see 3.5), `growth` bonuses, positional `affinity` and a unique `gear`.
- **Example Data Contract**:
  ```json
  {
    "id": "char_001",
    "name": "Lonesome Sniper",
    "tier": 1,
    "data": {
      "base_traits": { "power": 90, "agility": 40, "impact": 100, "defense": 50, "finesse": 70 },
      "growth": { "power": 10, "agility": -20, "impact": 20, "defense": -20, "finesse": 0 },
      "affinity": { "front": "F", "close": "E", "mid": "C", "back": "A" },
      "gear": { "id": "gear_001", "name": "Longshot Rifle", "description": "Increases damage dealt through defense penetration by 25%." }
    }
  }
  ```

### 3.3 Support Cards (SC)
- Cards equipped into Support Deck slots before commencing a Training Run.
- Not star-upgradeable, but feature **Level Progression** (starting at Lv. 1):
  - **Tier 1 (Rare / R)**: Max Level **30**
  - **Tier 2 (Super Rare / SR)**: Max Level **40**
  - **Tier 3 (SSR)**: Max Level **50**
- Levels are upgraded outside the gacha reward catalog using in-game currencies.
- Player currencies include power, agility, impact, defense, and finesse shards as planned support-card upgrade materials. They start at zero and are separate from character duplicate shards; earning, spending, and upgrade costs are not yet implemented.
- Provide training event opportunities, stat gains, and teachable battle skills.
- **Example Data Contract**:
  ```json
  {
    "id": "sc_001",
    "name": "Pre-emptive Ambush",
    "tier": 1,
    "data": {
      "skills": [
        "First Strike Training"
      ]
    }
  }
  ```

### 3.4 Rarity Tiers & Pull Odds (Identical for Both Banners)
- **Tier 1 (Rare / 1★ / R)**: 79% base pull rate (Pulls 1–9).
- **Tier 2 (Super Rare / 2★ / SR)**: 18% base pull rate (Pulls 1–9).
- **Tier 3 (SSR / 3★ / SSR)**: 3% base pull rate (Pulls 1–9).
- **Pity & 10th Pull Guarantees**:
  - Pull 10 guarantees at least `Tier 2` (Super Rare / 2★ / SR) or `Tier 3` (SSR / 3★).
  - `ssr_offset`: Dynamic 10-pack cycle pity guarantee ensuring at least one `Tier 3` (SSR / 3★).

### 3.5 Traits (Trainable Stats & PvE Math Basis)
Five traits are improved in Training Mode (akin to *Umamusume* stats) and drive all PvE math:
| Trait | Role in PvE | Baseline formula (`TraitMath`) |
|---|---|---|
| **Power** | Raw damage base value. Maxed by most characters. | `damage = power` |
| **Agility** | Attack speed / fire rate. | `attacks/s = 0.5 + agility / 200` |
| **Impact** | Penetration of enemy armor. | `penetration = impact / 2` |
| **Defense** | Health and armor (damage reduction). Prioritized by tanks. | `maxHP = max(10, 10 × max(defense, (average of five battle traits + defense) / 2))` |
| **Finesse** | Reserved for future skill mechanics; it does not affect prototype battle evasion. | `skill chance = finesse / 1000` (planned) |

- Damage reduction: `effectiveArmor = max(0, armor − penetration)`, `reduction = effectiveArmor / (effectiveArmor + 100)`.
- Current battle evasion uses Agility: `min(35%, agility / (agility + 1900))`, yielding 5% at 100 Agility.
- *All formulas are placeholders to be tuned.*

### 3.6 Trait Growth Bonuses
- Every character has a per-trait `growth` modifier in percent (e.g. `+20`, `-20`) applied to all training gains: `gain × (1 + growth / 100)`.
- Example: **Lonesome Sniper** — Power `+10%`, Impact `+20%` (greatly improved), Agility `-20%` and Defense `-20%` (greatly reduced).
- This limits growth in off-role traits, so players are automatically rewarded for building the character correctly.
- Range is `-20%` to `+20%`. Growth does **not** scale with tier (star rank).
- Growth is not meant to be balanced across characters; it expresses the character's fantasy.

### 3.7 Unique Gear
- Each character owns a gear record containing an `id`, `name`, and descriptive `description`.
- The gear `id` is the identifier used to register its combat behavior; gear descriptions are display text, not executable rules.
- Example: **Battle-worn Katana** (`gear_003`) — every third attack, including an evaded one, immediately schedules an additional Agility-based double-slash in the simulation.

### 3.8 Positional Affinity
- Similar to *Umamusume* running strategies (Front Runner, etc.). Four range steps (JSON key in brackets):
  1. **Front Line** (`front`): tanks and melee.
  2. **Close Range** (`close`): melee with longer reach, short-ranged weapons like shotguns, short-ranged magic.
  3. **Mid Range** (`mid`): classic rifle range and most magic. No melee (unless a special type).
  4. **Back Line** (`back`): only special long-range characters such as snipers, possibly very long-range magic, and supporters (e.g. healers) or other special characters that target allies rather than enemies.
- Each position has a grade: `S`, `A`, `B`, `C`, `D`, `E`, `F`.
- Default rules:
  - At least one of the four positions is always `A`.
  - `S` is never a default grade; it can only be reached through play.
- Progression limits (based on the starting grade):
  - `D`: can only reach `A`/`S` with very deep commitment.
  - `E`/`F`: can never reach `A` or `S` (capped at `B`).
- Example: **Lonesome Sniper** — Front `F`, Close `E`, Mid `C`, Back `A`.
- Affinity will scale combat effectiveness when a character is deployed in a given squad position (multipliers TBD).

### 3.9 Skills
- Skill definitions live in `data/skills.json` and may declare allowed battle lanes. Skill effects and their mechanics are implemented in code, not modeled in JSON.
- Skills may also restrict the character's main trait. Incompatible skills remain visible but disabled in the shop; lane restrictions do not prevent purchases.
- The shop lists trait-incompatible skills after compatible skills and purchased skills last. Purchased skills have a muted green tint; selected skills and the purchase button use green.
- Unaffordable, trait-compatible skills show their cost in red and retain a muted version of their tier color. Trait-incompatible costs are light gray instead.
- Every skill version has its own ID; the learned skill list stores those IDs directly.
- Selective Targeting Basic (`skill_001a`) costs 20 skill points; Advanced (`skill_001b`) costs 25 additional skill points.
- Selective Targeting has no lane requirement. When the foremost occupied enemy lane has multiple living targets, it has a 25% basic / 40% advanced chance to choose the lowest-health one.
- Early Morning Motivation (`skill_002a`) adds 5% damage until the first opposing combatant is defeated. Vengeance (`skill_003a`) adds 15% when more allies are defeated than alive. Active damage bonuses are added together and applied to the final calculated damage.
- Battles use each character's learned skill IDs and each enemy profile's configured skill IDs; characters with no learned skills receive no defaults. Successful triggers are included in replay logs.

---

## 4. Systems Breakdown

### 4.1 Training Mode (Core Progression)
- Select 1 Trainee Character + six unique Support Cards. Cards belonging to the trainee's character are unavailable; incompatible cards remain visible in saved presets, but must be replaced before continuing.
- The trainee selection grid shows each owned character's name and current star tier over the bottom of their portrait.
- Finished trainees have a backend-stored score based on total traits and additive skill bonuses; unspent SP are lost. `FinishedTraineeRanking.GetRank(score)` maps the score to a rank using adjustable thresholds, with optional custom thresholds.
- Multi-turn progression:
  - Fixed run length of **36 rounds** (3 years, 12 months/rounds each).
  - Max 1 simultaneous active training run per user stored in MongoDB `training_runs`.
  - **Energy System (0–100 Base Energy, can scale with events/SCs)**:
    - Physical facility training (Power, Agility, Impact, Defense) consumes `15 Energy points`.
    - **Finesse Facility Training**: Does not cost energy; instead **restores 10% of max energy in points** (e.g. `+10 Energy` for 100 max energy).
    - **Rest Action**: Recovers `+50 Energy points` (cannot rest if energy is already at max energy).
    - **Failure Rate Mechanics**:
      - Standard physical facilities (Power, Agility, Impact, Defense): Starts at the **50% Energy mark** (when current energy < 50% of max energy). Increases by `2% for every 1% below 50%` (e.g. at 40% energy = 20% fail rate, 0 energy = 100% fail rate).
      - **Finesse Facility**: Starts below the **33% Energy mark**. Increases by `3% for every 1% below 33%` (e.g. at 30% energy = 9% fail rate, 0 energy = 99% fail rate).
    - If training fails, energy is consumed (or no energy restored for finesse), 0 stats are gained, and no other penalties are applied.
  - **5 Facilities & Stat Distribution**:
    - Stats are capped at `1000` max per trait.
    - Each facility trains its primary trait and also a secondary trait at `30%` of base value:
      - **Power** -> secondary **Impact**
      - **Agility** -> secondary **Defense**
      - **Impact** -> secondary **Agility**
      - **Defense** -> secondary **Finesse**
      - **Finesse** -> secondary **Power**
    - If the main stat is capped, secondary stat still gains independently.
    - Base Gains: Level 1 starts at `10 pts` main (30% secondary), and each level adds `+2 pts` (L1: 10, L2: 12, L3: 14, L4: 16, L5: 18).
    - Character growth percentages scale the gains: `gain × (1 + growth / 100)`.
  - **Facility Level Progression**:
    - Facility levels range from 1 to 5.
    - Every 3 uses of a facility automatically increases its level by 1.
  - **Support Cards & Rainbow Training**:
    - Each Support Card has an assigned facility type (`power`, `agility`, `impact`, `defense`, `finesse`).
    - Support Cards randomly distribute across facilities on each turn.
    - Support Cards start with `20%` bond gauge and gain `+15%` bond whenever the player trains at their facility (only cards sitting at the selected facility gain bond).
    - **Rainbow Training**: Triggers only when a card's bond is `≥ 80%` and the card is currently sitting at its matching facility. Boosts training yield multiplicatively based on card tier: `+10%` (Tier 1 / R), `+15%` (Tier 2 / SR), or `+20%` (Tier 3 / SSR).
  - **Two-Click Action Confirmation & Live Preview**:
    - In frontend UI, first click on any facility or Rest button previews stat gains, energy change (cost/restore), failure chance, and list of support cards currently sitting at that facility.
    - Second click on the same button executes the action via backend API.
- Upon round 36 completion, the run completes and trainee is prepared for graduation.

### 4.2 PvE Auto-Battler (Combat)
- Mission selection uses 3–8 finished trainees with distinct character IDs in player-selected Front, Close, Mid and Back slots (two per lane). The formation runs horizontally from Back to Front, with the second slot offset left. Selecting a slot opens a popup listing trainees by score with rank and affinities; selecting an already-used character moves them to the chosen slot, swapping any occupant into their former slot. Selected slots show the lane, affinity, and any nonzero affinity bonus or penalty. Clicking the darker background closes the team selector or candidate picker. The saved default team is reusable, and the backend supports multiple team IDs. The Start expedition button uses the login sprite and green availability colors; the candidate picker centers Clear slot along its bottom edge and uses a gray top-right X to close.
- Starting the saved team opens an endless one-way expedition map with connected, vertically scrollable waypoints. The map initially shows BASE without scrolling and displays "Expedition Start" for two seconds. On a fresh run, the party then moves to waypoint 1 over two seconds; scrolling and battle selection stay locked until arrival. When an abandoned run carries over travel time, scrolling becomes available as soon as the start text disappears while the party continues moving for the remaining time; battle selection stays locked until arrival. The remaining time until an abandoned run's saved deadline continues to count down while the player is away. The starting node is labeled BASE, completed nodes are green and labeled Completed, and the next destination is gray during travel then orange and labeled Battle when ready. Hovering over a waypoint highlights it; node labels omit numbers and rewards. During later travel intervals, the party progresses continuously from the current waypoint to the next using server-synced time. The first battle has one Training Dummy, and each next battle adds one enemy at a random Front, Mid, or Back position. The party is fully restored between battles. Each later waypoint unlocks after the configured travel interval (300 seconds by default); its countdown is server-timed, and elapsed waypoints can be completed immediately after returning. The map always displays total expedition rewards. Abandon Expedition is enabled only while waiting for the next waypoint; abandoning ends the run but preserves all previously awarded tokens and carries the remaining travel time into the next run. Wins award 25 tokens for battle 1, 50 for battle 2, and increase by 25 tokens per battle; a loss ends the run and allows a new one. On returning to the map, the reward popup shows new and previous token totals with a Claim button; claiming counts the new tokens into the total over one second, then requires Continue to return to the map. A defeat popup shows the total; Claim reveals Continue, which returns home.
- The battle screen shows replay progress at the top without a numeric timestamp; the bar covers combat only and stops at completion before the result presentation. Skip fast-forwards to the final three seconds; it then changes to End, which skips the rest of combat. When Victory or Defeat appears, the button disappears. On victory, the first click teleports surviving characters offscreen while leaving the result text visible, and a second click returns to the map; defeat returns to the map on one click. Without clicking, surviving characters cheer and leave normally. On returning to the map, the reward popup is shown.
- During battle replay, the top-right speed button toggles between 1x and 2x playback. Pauses and gear introductions still pause the replay, and the previous time scale is restored when leaving the battle.
- The HomeScene gacha button opens the `GachaSelectionScreen` prefab with standard and daily featured banners for both characters and support cards. Featured names show the character's main-trait icon or the support card's facility icon. Featured character images are loaded from `Resources/Images/Characters` by character ID; support-card images are loaded from `Resources/Images/Cards` by card ID. Missing images are hidden. Daily tier-3 features rotate at midnight UTC; the featured banners show a countdown based on the server's expiry time and the device clock. Each tier-3 pull has a 50% featured chance, otherwise using the normal pool (which can also contain the feature). Every banner costs 900 tokens for 10 pulls. Clicking the darker background closes the selection.
- Pulled support-card rewards display their card title and use `Resources/Images/Cards/<card_id>` when available; otherwise their tier prefab remains unchanged.
- After login, the daily bonus is checked before showing a blocking popup for available rewards. Claiming credits 100 tokens and refreshes the displayed balance. The reward resets at midnight UTC; missed days do not accumulate. Failed checks and claims can be retried from the popup.
- Enemy formations support increasing combatant counts in Front, Mid and Back; the expedition chooses each dummy's lane randomly.
- Enemies are loaded from `data/enemy.json`; tier is an integer mapped to Grunt (1), Elite (2), and Boss (3). Current training dummies are Grunts and carry Basic Selective Targeting.
- Gear `gear_001` lets its bearer assassinate one Grunt below half health once per battle; it may select a Grunt from any lane.
- Attacks prioritize the foremost lane with living opponents, then choose a living target uniformly at random within that lane. Selective Targeting may choose the lowest-health target in a multi-target lane.
- Automated combat resolution: Each combatant attacks independently based on agility; learned skills can modify target selection or damage, and activated skills are included in replay actions.
- Combatant health bars show current and maximum HP as centered dark text throughout the battle replay.

---

## 5. Technical Architecture & Integration (FE <-> BE)

### 5.1 Backend (Python / Flask / MongoDB)
- **API Endpoints**:
  - `GET /`: Health check.
  - `GET /connect?player_id={id}`: Player handshake and profile load.
  - `GET /player-stats?player_id={id}`: Player token and trait shard balances and pack stats.
  - `GET /player-characters?player_id={id}`: Owned characters with catalog data, current tier, and character-shard balance.
  - `POST /player-characters/{character_id}/upgrade?player_id={id}`: Atomically spends the tier's required character shards, increases the owned character by one tier (up to 5), and returns the updated character.
  - `GET /player-support-cards?player_id={id}`: Full support-card catalog enriched with the owner `character_name`, five-value progression arrays for `skill_point_bonus`, `facility_priority`, `rainbow_bonus`, `training_bonus`, and `recovery_bonus`, the player's `copy_level` (1–5), and spendable `multiples`; unpulled cards default to level 1 and zero multiples.
  - The backend `/user-cards` catalog lists owned support cards and allows editing `copy_level` and `multiples` or deleting a card through `/database/user-cards`; the page labels these fields as level and shards.
  - `POST /player-support-cards/{card_id}/upgrade?player_id={id}`: Atomically spends all available multiples up to the number needed to raise copy level to 5, in one operation; any excess multiples remain available for shredding. Card tier and training `level` are unchanged.
  - `POST /player-support-cards/shred?player_id={id}`: Converts multiples beyond each card's five-copy cap into tier-specific dust (one dust per excess copy) and returns updated card progress and currency balances.
  - `POST /player-characters/shred?player_id={id}`: Converts shards from 5-star characters into global `character_shards` at a 1:1 rate, returning updated characters and currency balances.
  - `GET /daily-login?player_id={id}`: Current UTC reward date, availability, reward list, and player stats.
  - `POST /daily-login/claim?player_id={id}&date={UTC-date}`: Atomically claim the displayed reward and return updated player stats. Retrying a claimed date does not award it twice; an expired unclaimed date must be checked again.
  - `GET /gacha-pack?player_id={id}&target={character|support_card}`: Executes 10-pull pack on target banner returning integer tiers (`tier: 1..3`) and debits tokens.
  - `GET /training/start-or-resume?player_id={id}&character_id={id}&support_card_ids={id1,id2,...}`: Returns an active or completed-but-unfinalized training run, or initializes a new one when none exists. The response includes the character's `training_texts` array.
  - `GET /training/state?player_id={id}`: Fetches the current active or completed-but-unfinalized run and its `training_texts`. Clicking the trainee displays a locally selected message for three seconds without an additional request.
  - `GET /database/skills` and `GET /database/events`: Read-only catalogs used to resolve character skill IDs and event IDs into display names and descriptions.
  - `GET /training/skills?player_id={id}`: Returns available skills with each skill's effective `purchase_cost`, `purchased` state, `trait_restrictions`, and `trait_compatible` for an active or completed-but-unfinalized run. Skills gated by event effects appear only after their event finishes. The shop disables skills when `trait_compatible` is false; the backend also rejects incompatible purchases. Advanced skills cost the full tier total when acquired directly, or only the additional SP when upgrading an owned Basic skill.
  - `POST /training/skills/purchase?player_id={id}` with `{"skill_ids":["skill_001a"]}`: Purchases the selected skill IDs, updates the trainee's assigned skills and both training-run SP balances, and returns the updated run. Purchases remain available until the completed run is finalized. Only one version in each skill family may be selected at once.
  - `GET /training/event?player_id={id}`: Returns the pending event (`event_id`, `name`, `text` lines, `choices`, `animations`, `selected_decisions`, `page`, `total_pages`, `pages_remaining`, `effects`). Animations specify an actor, animation name and zero-based `before_line`. Effects may specify a `decision` choice ID; an `unlock_skill` effect includes `skill_id` and `skill_name`. The run JSON carries `event_id` only while an event is pending; training, rest and skill purchases return 400 until it is finished.
  - `POST /training/event/advance?player_id={id}` with optional `{"choice_id":"..."}`: Records the choice and moves to the next page, or on the last page applies matching effects and returns `finished: true` with the updated run (no `event_id`). The client shows text, choice buttons, and animation cues in the event overlay, and floats the applicable effects during the final call.
  - `GET /training/train?player_id={id}&facility={power|agility|impact|defense|finesse}`: Executes training action on the selected facility.
  - `GET /training/rest?player_id={id}`: Executes rest action to recover energy.
  - `POST /training/end?player_id={id}`: Cancels an active run without saving a finished trainee, or finalizes a completed run as a finished trainee; either action removes the pending run. Training and rest actions do not finalize a run; suspend or closing the game leaves it resumable until this endpoint succeeds.
  - `GET /player-battle-teams?player_id={id}` / `POST /player-battle-teams?player_id={id}`: Loads saved teams and affinity modifiers, or saves a team of trainee IDs with lane and slot assignments.
  - `GET /battle?player_id={id}&team_id={team}`: Simulates a saved team and returns positioned combatants with slot indices and timestamped replay actions. Without a team ID, the backend retains automatic selection.
  - `GET /battle-run?player_id={id}`: Returns the persisted active expedition and the server-timed availability of its next waypoint.
  - `POST /battle-run/start?player_id={id}&team_id={team}`: Validates the saved team and starts an endless expedition; active runs cannot be replaced.
  - `POST /battle-run/battle?player_id={id}&run_id={run}&battle_number={n}`: Simulates the next stage, returns its replay and updated stats, and awards 25 tokens per battle number; defeat ends the run.
  - `POST /battle-run/abandon?player_id={id}&run_id={run}`: Ends an active expedition only while its next battle is still locked; previously awarded tokens are retained.
  - `battle-run.travel-duration-seconds` (`BATTLE_RUN_TRAVEL_DURATION_SECONDS`, default `300`): Server-configured real-time interval between waypoint unlocks.
- **Data Stores**:
  - `data/characters.json`: Character catalog definitions with integer `tier` (`1`, `2`, `3`).
  - `data/support_cards.json`: Support card catalog definitions with integer `tier` (`1`, `2`, `3`) and assigned `facility`.
  - MongoDB `users`: Player profiles, tokens, trait shards, global character-shards, and tier-specific card dust.
  - MongoDB `user_support_cards`: Player support-card copy levels and spendable duplicate multiples.
  - MongoDB `training_runs`: Active training run states.

- **Response Contract**:
  - Every pulled reward carries `type` (`character` | `support_card`) and `awarded_at`.
  - `/connect`, `/player-stats` and `/gacha-pack` all return the same `stats` object (`name`, `tokens`, `trait_shards`, `character_shards`, `tier1_dust`, `tier2_dust`, `tier3_dust`, `packs_opened`, `ssr_offset`, `sr_offset`). `trait_shards` contains the five trait balances.

### 5.2 Frontend (Unity C#)
- **Data Structures** (`GachaData.cs`, `PlayerData.cs`):
  - `Tiers`: tier constants (`Rare`/`SuperRare`/`SSR` = 1/2/3), `Clamp()` and `ShortName()` (`R`/`SR`/`SSR`).
  - `GachaReward`: wire format of a pulled item (`id`, `name`, `tier`, `type`, `data`); support-card rewards also include `character_name`. Provides `IsSupportCard`, `ToCharacter()`, `ToSupportCard()` and the display `Label`.
  - `CharacterData`: `id`, `name`, `tier` (1–5 stars), `traits`, `growth`, `affinity`, `gear`; `StarsDisplay` (`"1★"`…`"5★"`).
  - `CharacterCatalogData`: catalog traits, growth, main trait, affinity, gear, and purchasable skills.
  - `OwnedCharacterData`: owned `character_id`, catalog character, current `tier`, and character `shards`; the home upgrade window has Characters and Cards tabs, posts upgrades, and previews batch shredding before acceptance.
  - `Traits` (power/agility/impact/defense/finesse), `PositionAffinity` (front/close/mid/back, `Rank()`, `Grade()`, `Ceiling()`, `IsValidDefault()`), `GearData`, `TraitMath` (baseline PvE & growth formulas).
  - `SupportCardData`: `id`, `character_name`, `title`, `tier` (1–3), training `level`, copy `copy_level` (1–5), spendable `multiples`, and `skills[]`; `MaxLevel` (30/40/50). The five catalog progression arrays are indexed by `copy_level - 1`; the larger upgrade popup shows the character or card portrait on the left and previews the final level and stat values from all multiples spent, or the next level's values when none are available. Character shard balances show before-and-after values, with an unaffordable negative amount in red. The popup closes with a gray X in its top-right corner; confirm is green when available, and unavailable confirmation is disabled with a muted green-gray tint. The Shred button reuses the login sprite and is green only when shredding is available. Dismissible battle, gacha, upgrade, and detail backdrops are darkened; the training character-selection background retains its original tone. New training runs resolve progression values from the player's copy level and store the effective bonuses. Card upgrade and training selection show the owning character name before the card title, and the training card-selection UI shows five filled/empty circles for copy level.
  - Character and support-card images in upgrade, training selection, and gacha rewards open a right-click details popup with the image and current values; gacha rewards display base-tier/base-copy values. Character details use a centered name/title/stars header, facility-icon trait/growth table, and back-to-front affinity table. Card details show the card name, character name, copy circles, and a two-column stat table with a facility icon. Clicking the popup backdrop dismisses it.
  - `PlayerData`: `playerId`, server `stats` (tokens, character-shards, and tier-specific dust), and the rosters of acquired characters and support cards.
- **Scene Singletons** (`Singleton<T>`, registered in `Awake`, use `X.Instance` from `Start` or later — never link them in the Inspector):
  - `GameClient`: login, stats refresh and pack pulls (`Pull(banner)`); events `OnLoginSuccess`, `OnPullStarted`, `OnPullFinished`.
  - `GachaItemSpawner`: presents rewards (`Line` or `SingleItemOnClick` with anticipation reveal, pull indicators and Skip Rares); events `OnSequenceStarted`, `OnSequenceEnded`.
- **Other Components**:
  - `GachaPullButton`: one per banner (`targetGacha`), shown only while logged in and no reveal sequence is running.
  - `RotateScript`: mouse-drag rotation of a reward model.

---

## 6. Brain Dump & Roadmap Sandbox

- **Idea 1 - Support Card Friendship / Bond Level**: Reaching max bond with a support card during training unlocks a rainbow training event with guaranteed Super Rare skill inheritance.
- **Idea 2 - Duplicate Shard Converter**: Pulling duplicates of a character converts into Star Shards to ascend the character from 1★ up to 5★.
- **Idea 3 - Abomination Factions & Weaknesses**: Abominations classified into Eldritch, Necrotic, and Behemoth with specific skill counter-mechanics.
- **Idea 4 - Inherited Traits / Legacies**: Graduated characters can act as mentors/ancestors for future trainees, passing down unique passive traits.
- **Idea 5 - Asynchronous Arena (PvP)**: Pitching graduated squads against other players' trained teams in automated tactical clashes.
