# Stadens fall — Asset Pipeline

**Status:** Draft for review  
**Scope:** Visual style, modular asset production, source files, integration in Godot, character and environmental variation, investigative presentation, quality assurance and production workflow.

This document refines [Game Design](game-design.md), [World Model](world-model.md), [Domain Model](domain-model.md), [Procedural Generation](procedural-generation.md), [Content Format](content-format.md), [Investigation Design](investigation-design.md) and [AI Design](ai-design.md).

Its purpose is to establish a sustainable way to produce and expand the assets required by *Stadens fall*. The project must achieve a coherent appearance while remaining manageable for a small development effort and supporting locally executed AI alongside 3D rendering.

This document describes the intended long-term production pipeline. It does not imply that every asset category, animation, seasonal variation or environment must be delivered with the first mystery.

Items marked **proposed** are recommended technical directions or production policies to be refined during specification and prototyping. **Open** items remain decisions for subsequent work. Illustrative asset names, layouts and counts are not canonical town or character definitions.

---

## 1. Production principles

1. **Coherent stylised realism.** Recognisable Swedish surroundings, believable proportions and simplified detail take precedence over photorealism.
2. **Reuse before duplication.** Shared building components, interior layouts, furniture, materials, rigs and other reusable assets should reduce the cost of each subsequent mystery.
3. **Small and convincing before large and empty.** Produce assets for a compact town that can feel alive at its initial geographical scale.
4. **Gameplay and visual integrity.** Assets must support the relevant physical dimensions, appearance, spatial relationships, accessibility and historical conditions defined in the world and mystery data.
5. **Appearance is not investigative relevance.** Important evidence should not be identifiable merely because it has a higher production quality, different shader or special level of detail compared with similar ordinary items.
6. **Semantic identity is not a mesh.** People, buildings, vehicles, garments and objects retain stable domain identities independently of their visual representation.
7. **Gradual catalogue expansion.** New hairstyles, bodies, clothes, furniture, vehicles, trees and building modules should be introduced without invalidating existing assets, saves or world history.
8. **Separate sources from integrated assets.** Preserve editable source material and reproducible export/import settings. A concept image alone is not a production-ready 3D asset.
9. **Plan for local AI.** Visual complexity, animation and resource consumption must leave a practical budget for locally executed dialogue and future speech processing.
10. **Review and verify early.** Establish representative visual and technical references before producing a large volume of town assets.
11. **Content production should not require unnecessary engine work.** Once supported asset families, import rules and gameplay interfaces exist, adding ordinary compatible variants should primarily be a content-production task.

---

## 2. Visual direction and style reference

### 2.1 Stylised realism

The agreed visual direction is stylised realism, with simplified geometry, clear silhouettes, restrained colours, believable lighting and recognisable functional objects.

The goal is not exact photographic detail or highly exaggerated low-poly cartoon graphics. Imperfect photorealistic characters and surfaces can draw more attention to shortcomings than a deliberate and consistent stylised treatment.

The fictional town should feel Swedish: familiar building proportions, entrances, street furniture, shopfronts, road markings, seasonal vegetation and everyday interiors. It should not be a reproduction of a specific proprietary game or require a real-world town to be copied.

Visual design should account for the distance at which an object is normally seen. Buildings viewed from the street must have convincing proportions and recognisable features. Items inspected at close range need sufficient clarity for their intended investigative interaction.

### 2.2 The reference environment

Before committing to large-scale asset production, create a small playable reference environment in Godot:

- A street corner with a residential or mixed-use building.
- A ground-floor shop with a recognisable entrance and shopfront.
- A pavement, kerb, road surface and a small set of street details.
- A tree on the pavement and a car parked on the adjacent road.
- A small number of inhabitants with representative clothing and proportions.
- Appropriate daylight and a deliberately coherent material palette.
- At least one representative object that can be inspected at close range.

The existing concept image of the Swedish small-town corner is a reference for composition, atmosphere and building character, not a requirement to reproduce its level of photographic detail. The actual game assets should be simpler.

**Proposed:** add a small accessible room or shop interior to this reference scene, along with a door, ordinary furnishings and a readable object. This tests that outdoor and indoor lighting, character scale, navigation and close examination belong to the same style.

The reference should be assessed from the third-person gameplay camera and during a close inspection interaction, not solely as a manually composed screenshot.

It should also test a representative period-appropriate outfit, a seasonal tree variant and a small number of moving pedestrians when the necessary systems are available.

### 2.3 Visual reference approval

The project owner approves the reference direction before substantial asset packs are produced. Review:

- Overall level of stylisation, proportions and colour palette.
- Character appearance relative to architecture and vehicles.
- Visibility of details from the intended camera.
- Readability of Swedish signage and physical investigation material.
- Consistency between exterior and interior treatment.
- Lighting under representative time-of-day and weather conditions.
- Performance together with supported movement, simulation and local AI processing.

**Proposed:** maintain a concise visual style guide derived from the approved environment. It can include annotated screenshots, approved materials, example character proportions, scale references and representative detail levels.

Do not freeze final triangle counts, texture sizes or target frame rates solely from a concept image. Establish measurable budgets from playable prototypes and the intended hardware.

---

## 3. Asset categories and catalogue structure

Assets are reusable presentation resources or resource families, not individual occupants or objects in the world.

| Family | Examples | Reuse strategy |
| --- | --- | --- |
| Building components | Wall bays, doors, windows, roofs, balconies, stairs, shopfronts. | Modular dimensions, compatible joins and material variants. |
| Building and interior templates | Apartment blocks, dwellings, offices, shops, hotel rooms. | Shared layout and geometry with unique spatial instances and suitable furnishings. |
| Street and infrastructure | Roads, kerbs, pavements, lamps, benches, signs, railings. | Reusable segments and placement anchors. |
| Characters | Compatible bodies, heads, hair, eyes, facial features, shoes and accessories. | Shared character conventions, validated compatible variants and semantic metadata. |
| Clothing | Tops, trousers, coats, uniforms and footwear. | Reusable garment families, compatible body fits and material/colour variants. |
| Furniture and ordinary objects | Beds, desks, chairs, bags, books, crockery, papers, appliances. | Shared library of reusable individual items and furnishing groups. |
| Vehicles | Civilian and police cars, later buses and trains. | Vehicle classes, reusable mechanical conventions and instance-specific characteristics. |
| Vegetation and environment | Trees, bushes, ground cover, seasonal and weather-related resources. | Shared species families, seasonal representations and consistent anchors. |
| Investigation resources | Readable notes, photographs, evidence-related objects and reports. | Reusable presentation types with authoritative instance-specific contents. |
| Sound and interface resources | Footsteps, doors, urban ambience, icons and Swedish interface assets. | Shared event/material categories and coherent presentation rules. |

Each asset family should expose appropriate semantic and technical metadata to support [Content Format](content-format.md) and [Procedural Generation](procedural-generation.md).

A household may own several identical model instances. A person may keep the same coat as a later catalogue introduces another coat. The asset ID and the individual garment or object ID must remain distinct.

---

## 4. Recommended authoring tools and source formats

### 4.1 Tool roles

**Proposed:** use Blender as the principal editable 3D asset authoring tool and Godot as the runtime integration and gameplay testing environment.

Blender is intended for modelling, modular geometry, UV preparation, materials, simple rigging, animations and appropriate scripted asset production. Godot is intended for imported presentation scenes, collision and interaction integration, navigation, lighting, runtime materials and application testing.

The exact tool versions, import options and compatibility policy will be pinned during technical design. Select and test a supported combination before producing significant quantities of assets.

**Proposed:** prefer glTF 2.0/GLB as an initial interchange/export format for assets that fit its supported workflow. Keep editable Blender sources separately. Godot-specific scene conventions, shaders and other integration resources should remain distinct from the original authoring sources.

Do not assume that every Blender material, modifier, rig constraint or simulation will export with identical behaviour. Test representative models, animations and materials through the actual import pipeline. Bake or simplify authoring-only constructs when appropriate.

### 4.2 Source and delivery formats

| Asset class | Proposed editable source | Proposed runtime/interchange representation |
| --- | --- | --- |
| 3D models and rigs | Blender project files, optional procedural creation scripts and referenced textures. | Validated GLB/glTF imports or another tested representation. |
| Textures and image assets | Lossless master images and relevant layered/editable source where useful. | PNG or another appropriate importable source; engine-managed runtime compression when validated. |
| Materials | Controlled material parameters, texture maps and editable source definitions. | Shared Godot materials or imported compatible materials. |
| Animation | Editable rig and animation source. | Compatible exported animations or runtime animation resources. |
| Readable documents | Authoritative structured text, layout templates and reviewed graphical elements. | Readable in-game presentation, optional rendered preview and preserved acquisition records. |
| Environmental audio | Original recordings or generated master audio and approved edits. | Appropriate tested audio format and engine import settings. |
| Metadata | Validated content definition/catalogue files. | Versioned runtime catalogue and asset mappings. |

These choices are proposals, not a commitment to a specific codec, texture compressor, colour management system or file layout.

Source quality must be adequate for later changes. Avoid retaining only a compressed screenshot of a sign, a document or a texture that will need future corrections.

### 4.3 Repeatable exports

**Proposed:** centralise conventions and automate repetitive export and validation where practical. Blender scripts may generate repetitive architecture, modular geometric variants, export batches and technical previews.

A script should accept documented inputs, reproduce its intended output and preserve manually reviewed content. Generated source files must be inspectable and editable where appropriate.

Manual creative choices, such as a distinctive hotel facade or a case-critical object, should not be overwritten merely because the procedural asset script is rerun.

---

## 5. Production responsibilities and collaboration

The project can benefit from dividing asset production into planning, generation, technical construction, integration and review rather than spending all coding-assistant capacity on individually creating repetitive content.

### 5.1 Suggested division of work

| Activity | ChatGPT assistance | Kiro and engine work | Project owner |
| --- | --- | --- | --- |
| Visual direction | Propose concept images, visual references, palettes and asset briefs. | Build the representative playable scene and camera/lighting tests. | Approve the style and production scope. |
| Textures and 2D assets | Generate candidate surface images, decals, fictional signs, document layouts and reference sheets; assist image preparation and validation where supported. | Integrate approved files, configure materials/imports and connect resources to content metadata. | Review visual consistency, ownership and accuracy. |
| 3D models | Plan modular geometry, write or assist Blender Python creation/export scripts and help construct simple reproducible assets where tooling permits. | Implement reusable import, scene, collision, navigation and interaction conventions. | Review geometry and guide distinctive architectural choices. |
| Characters | Develop appearance references, garment families, catalogue rules and representative combinations. | Implement and test a shared rig, animation system, character assembly and supported appearance controls. | Approve style and ensure the result fits the intended town. |
| Content authoring | Assist in producing catalogues, ordinary variation and reviewed candidate assets. | Provide loaders, validation, repeatable processing and compatible resource mappings. | Approve canonical designs and case-critical details. |
| Verification | Help review assets, tests, production checklists and visual discrepancies. | Run integrated functional and performance tests; fix implementation defects. | Inspect representative gameplay and approve release readiness. |

This is a recommended workflow, not an assumption that all proposed asset tools already exist or that the assistants have unattended access to the project repository.

ChatGPT can help produce images, texture candidates and code for repeatable geometric asset construction. A generated perspective image does not automatically produce a dimensionally correct, UV-mapped, rigged, collidable or optimised 3D asset.

Image-to-3D or other specialised generation tools may be considered later, if they produce editable output of sufficient quality and acceptable usage terms. Their results must satisfy the same verification process as manually created assets.

Kiro should concentrate on reusable systems, integration, automation and technical quality rather than repeatedly implementing bespoke logic for every ordinary object.

### 5.2 Asset brief and work request

Before producing a significant new asset or family, define its intended use.

**Proposed:** maintain a compact asset brief covering:

- Stable asset or family ID and a descriptive name.
- Category, expected visual style and reference images.
- Relevant real-world dimensions and required measurements.
- Intended camera distance and close-inspection requirements.
- Historical availability and permitted semantic variants.
- Related templates, material slots and compatibility dependencies.
- Required collision, navigation, interaction or attachment anchors.
- Whether animation or alternate states are required.
- Expected output/source format.
- Quality, performance and review requirements.

For a simple decorative item, a short catalogue entry and shared category rules may suffice. A distinctive building, new character rig or scenario-critical object requires a more detailed brief.

### 5.3 Production workflow

**Proposed asset lifecycle:**

1. Identify a content need from the current mystery or multi-case expansion roadmap.
2. Check whether an existing asset, template or compatible variant already meets it.
3. Define the asset brief and semantic requirements.
4. Produce a concept, blockout, source model, texture or other appropriate candidate.
5. Review and refine style, scale and substantive content.
6. Prepare technical exports and validated metadata.
7. Import, attach required interactions and test in Godot.
8. Evaluate in representative gameplay, including relevant conditions and performance.
9. Approve the asset as a versioned compatible catalogue entry.
10. Reuse it in future world definitions and generation rules.

An unreviewed candidate is not a published asset. Work-in-progress references, experiments and failed generations should not be selected by the runtime content catalogue.

---

## 6. 3D conventions and modular construction

### 6.1 Shared coordinate and scale contract

**Proposed:** establish a consistent metric world scale, with one game world distance unit representing one metre for ordinary physical dimensions unless a specific technical layer explicitly documents otherwise.

The asset pipeline must standardise:

- Units and dimensions of authoring sources and imported resources.
- Upright and forward directions and consistent export conversion.
- Pivot/origin conventions appropriate to each asset category.
- Transform, orientation and scale handling.
- Grid or snapping conventions for modular architecture.
- Attachment and interaction coordinate conventions.

The exact coordinate-axis conversion and grid increment should be verified through Blender-to-Godot tests before production contracts are fixed.

A nominal doorway, person, car, chair and staircase should agree in scale. Do not rely on arbitrary per-instance scaling to correct consistently incorrect source dimensions.

Scaling and model variation must not contradict dimensions that are significant to a mystery. A player's body height or a case-relevant footprint cannot be represented using unrelated measurements merely because a different mesh is convenient.

### 6.2 Meshes, materials and UVs

Assets should be clean and reusable for their intended purpose:

- Sensible topology and normals for the required shape and animation.
- No unintended holes, intersecting geometry or invalid faces visible in ordinary use.
- UVs or other documented texture-mapping arrangements suitable for shared materials.
- Predictable material slots and reasonable use of unique materials.
- Sufficient silhouette and geometric detail at the intended viewing distance.
- Appropriate simplification of invisible geometry.
- Consistent import transforms and usable pivots.

Preserve geometry important to an observation, physical interaction, silhouette or accessible spatial relationship.

**Proposed:** use shared surfaces and material families, with limited per-asset unique maps where they provide meaningful detail. Determine whether atlases, trim sheets, tiling materials or other approaches are justified through the reference environment.

A material upgrade should not require every asset using it to be individually edited. Published material changes must still follow content revision rules.

### 6.3 Collisions and navigation

Visual geometry is not automatically an appropriate collision mesh or navigation representation.

Provide suitable collision shapes for physical boundaries and interactive objects. Distinguish the need for collision, walkability, interaction detection and purely decorative presentation.

Doors, stairs, pavements, kerbs, entrances and furniture must be tested with the supported player and NPC movement systems. Doorways should remain usable with the supported character dimensions.

**Proposed:** define standard scene/metadata conventions for collision groups, navigation inputs, interaction anchors, occupied space and permitted placement surfaces. Kiro implements common integration mechanisms so compatible assets can reuse them.

Assets should not carry hidden, case-specific navigation or evidence logic merely to make one location work. Link relevant gameplay state through the world and investigation systems.

### 6.4 Asset identity and integration metadata

A published reusable asset should have:

- Stable asset ID and revision.
- Category and supported use.
- Reference to the approved source and runtime representation.
- Applicable dimensions and semantic characteristics.
- Required compatibility data and dependencies.
- Historical applicability where relevant.
- Relevant material, rig, animation, placement and interaction metadata.
- Any alternative visual states or supported level-of-detail representations.

Exact fields are defined in the content and technical schemas. Domain definitions refer to the asset ID or a stable presentation binding, not merely a mesh filename or editor node name.

---

## 7. Buildings, streets and interiors

### 7.1 Build a reusable architectural kit

The town needs a recognisable Swedish urban environment without requiring every wall and window to be produced uniquely.

**Proposed initial building kit:**

- Standard wall and facade sections for compatible building types.
- Windows, frames, sills, doors and entrances.
- Ground-floor shopfronts and sign mounting positions.
- Simple roof, corner and upper-floor components.
- Balconies, railings and stairwell details where needed.
- Shared masonry, plaster, painted wood, roofing and glass materials.
- Pavement, kerb, road and simple street furniture components.

Choose module dimensions and junction rules from the reference scene. The kit should support sufficient variation in colour, window arrangements, building depth, setbacks and other features without sacrificing historically plausible building proportions.

Distinctive landmarks such as the town hall, police station and town hotel may require more individually authored geometry. Reuse components when compatible with the intended design.

### 7.2 Building templates and instances

The same building template may be used for several individually identifiable buildings. Their addresses, entrances, occupants and histories belong to world definitions.

For a later million-programme residential area, six or seven blocks may share near-identical exterior geometry and common stairwell layouts. Differences in finishes, balconies, signage, surrounding vegetation and individual apartment furnishings can create sufficient variation.

Do not bake a particular address, resident name, police record or case-specific evidence into a shared building model. Attach unique signs, contents and relevant details to individual world instances as appropriate.

### 7.3 Exterior-only buildings and later interiors

A building may initially consist of an exterior representation, with its logical address, entrances and uses already defined.

To support later interiors, preserve coherent scale, floor heights, entrance positions, window placement and plausible internal volume during exterior production.

When a later mystery requires an interior, add the interior representation under the same building identity. It should be compatible with the previously established exterior and historical use. Any substantial historically meaningful layout change needs explicit approval and appropriate content/event handling.

**Proposed:** establish building-to-interior bindings and entrance anchors that permit an exterior-only building to obtain an accessible interior in a subsequent content release without changing the engine code for that address.

The exact implementation may use connected physical spaces, separately loaded interiors or another validated streaming approach. It must preserve spatial consistency for observation, access and investigative history.

An inaccessible interior remains inaccessible to the player unless the proper model and access conditions are available. Rendering an exterior does not grant permission to enter.

### 7.4 Furnishing and placement layers

Keep the building's structure separate from its fixed fixtures, standard furniture, household-specific furnishings and case-specific contents.

| Layer | Typical production |
| --- | --- |
| Structural shell | Authored reusable layout or distinctive building geometry. |
| Fixed fixtures | Compatible doors, windows, built-in kitchen elements and lighting. |
| Standard furnishings | Reviewed office, shop, hotel or other premise templates. |
| Household furnishings | A reusable furniture catalogue and compatible placement rules. |
| Personal possessions | Individual objects selected or authored for the occupants. |
| Case-specific content | Explicit authored objects, conditions, positions and presentation. |

**Proposed:** mark suitable placements or use validated placement rules for ordinary furniture, shelves, tables and small objects. Preserve door clearance, walkable routes, required visibility and access to important item positions.

An older couple and a family with children can inhabit the same floor-plan template while having different stored belongings. Their realised furniture must survive saving and subsequent compatible content additions.

---

## 8. Character production

### 8.1 Character architecture

The project needs inhabitants who look reasonably distinct without requiring every person to be sculpted and animated individually.

Semantic characteristics such as age, height, weight, eye colour, hair colour, hairstyle and shoe size are distinct from the visual asset parameters used to represent them.

**Proposed:** develop a compatible character assembly system based on a deliberately limited set of base bodies or body families, shared rig conventions, interchangeable appearance elements and validated clothing combinations.

The initial prototype should determine the feasible degree of variation. Possible techniques include supported body presets, morph targets, material colour variants and accessory meshes. Do not assume that all body dimensions can be independently morphed while every garment fits correctly.

A small number of coherent body and face variations is preferable to broad nominal character diversity with severe clipping, inconsistent proportions or broken animations.

A semantic attribute may initially be represented approximately where not significant to the investigation. If the scenario relies on a visible physical characteristic, that characteristic must be representable accurately enough for the player to make the intended observation.

The same applies to the player's selected character appearance and ageing between mysteries. Player visual options should use the supported character system rather than require a separate animation pipeline.

### 8.2 Rig and animation conventions

**Proposed:** standardise a common skeleton and skinning convention for compatible humanoid bodies, or a small number of explicitly supported rig families.

Establish:

- Bone naming and hierarchy conventions.
- Rest pose and compatible proportions.
- Skinning and attachment conventions.
- Supported body scaling or morph combinations.
- Animation compatibility and retargeting approach if needed.
- Attachment points for hair, clothing, accessories and carried objects.

Exact skeleton, animation graph and retargeting implementation belong in technical design and must be tested with representative assets.

Initial animation needs include credible idle, walking, turning and ordinary interaction behaviour. Driving, sitting, doors, object handling and additional actions can be introduced as their gameplay systems mature.

Detailed emotional facial animation, body-language deduction and advanced lip synchronisation are not required. Speech presentation can be simple while natural text and audio dialogue provide the core interview experience.

### 8.3 Appearance and historical variation

Hair, eyes, skin materials, faces, supported body types, accessories and other visual attributes should be catalogue entries or validated parameters. Existing persons retain their realised appearance unless a legitimate historical event changes it.

New hairstyle and body assets can be added over time. Such additions do not reroll old characters.

Ageing may use a controlled combination of supported appearance changes, such as hair colour or body/face representation, when appropriate. Exact ageing fidelity and changes to children or teenagers over long intervals require later studies.

Characters should remain recognisable from case to case. A new asset revision should not convert a known person into an unrelated face.

---

## 9. Clothing and footwear

### 9.1 Layering and compatibility

The garment catalogue should express both semantic characteristics and visual compatibility.

Possible metadata includes category, colour, material or appearance, season/context suitability, occupational use, historical availability, body/rig compatibility, size or fit range and layering constraints.

**Proposed:** use supported clothing layers or outfit groups, for example:

- Base clothing.
- Upper and lower body clothing, or a combined outfit.
- Outdoor clothing.
- Footwear.
- Headwear and accessories.

This is a logical structure, not a requirement for complete physical cloth simulation.

Clothing production should address clipping between garments, bodies and accessories using compatible fits, body masking, approved combinations or another tested method. Avoid random assembly of every top, jacket and body type without validation.

Where outerwear is removed, an appropriate supported indoor outfit must already exist underneath or be represented through a coherent layer/outfit transition.

### 9.2 Individual wardrobe state

A clothing model is distinct from an individual garment owned or used by a person.

The character's persistent wardrobe and current outfit are determined by the world and procedural-generation models. The visual system shows the corresponding selection from compatible assets.

A person may remove a coat at work or at home, wear it while walking outdoors, or keep it on during a short shop visit. A garment taken off remains a relevant possession at an appropriate location when required by the scenario.

Clothes, accessories, shoes and past outfits that matter to an investigation must remain traceable independently of current rendering state.

### 9.3 Initial and future apparel scope

For the first mystery, produce enough compatible garments and colour/material variation to support its required characters and a credible background population.

**Proposed:** prove the pipeline with a limited set of compatible bodies, ordinary indoor outfits, outdoor layers, basic footwear, hairstyles and the required police attire before adding many separate styles.

Police uniforms and other occupational garments should match the fictional setting and intended period without requiring every possible real uniform variant.

The catalogue can later expand with different seasonal garments, workwear, formal attire, additional hair options and more specialised footwear. Additions must respect compatibility and stable owned item references.

---

## 10. Vehicles and transport assets

The first mystery requires a limited, convincing set of civilian and police vehicles appropriate to its historical date. Additional models and public transport can be introduced as the town grows.

**Proposed:** establish a reusable vehicle representation contract covering:

- Model identity, dimensions, orientation and semantic class.
- Supported colour/material variants.
- Wheel positions, pivots and other required moving parts.
- Door, seating and passenger anchors where applicable.
- Collision shape, driver interaction and camera-related requirements.
- Lights and other visual states when needed by gameplay.
- Historical availability and relevant instance-specific display bindings.

A parked decorative vehicle may require less functionality than a drivable vehicle, but similar visible assets should not reveal investigative importance by inconsistent style or fidelity.

The player may drive personally or choose to be driven by a colleague. Assets used for these capabilities must fit the supported driving, passenger and observation systems.

Registration, ownership, current location, colour and historical use belong to the individual vehicle instance. Registration markings should be represented through controlled per-instance data rather than baked into every copy of a shared car model.

Use fictional manufacturer/vehicle designs and markings where practical, with believable periods and classes. Real branding is not required for the investigative experience.

Bus and railway asset families, stops, stations, passenger animation and operating details are future capabilities. Their production should follow the relevant case and spatial roadmap rather than block the first release.

---

## 11. Vegetation, weather and seasonal presentation

### 11.1 Plant families

Trees and other vegetation should be reusable, period- and environment-appropriate asset families, with sufficient visual variation for a small Swedish town.

The first reference environment includes a tree on the pavement. That tree can establish the intended silhouette, foliage treatment, material style, shadow behaviour and scale relative to people and buildings.

**Proposed:** organise tree families around a common base identity and consistent trunk/root anchor, with season-dependent foliage or visual variants as appropriate to the species.

Possible states include bare branches, spring foliage, full summer foliage and autumn colouring. Evergreen species can follow their own valid characteristics.

Not every plant family requires all variants before the first case. Produce the states needed by the first playable dates and prove that the catalogue can be expanded subsequently.

The same world tree retains its identity and position when the season changes. Its rendering variant must not generate a different physical tree identity or incompatible spatial obstruction.

### 11.2 Weather and daylight

The environment should support the world clock and appropriate seasonal daylight, including visibility differences between day, evening and night.

Weather presentation may include rain, cloudiness, wet surfaces, snow, fog or other conditions when supported. Season and weather remain distinct; a winter investigation does not necessarily mean a snow-covered city.

**Proposed:** use shared material and environmental parameters, suitable scene lighting and appropriate effect resources rather than duplicating the entire town for each combination of weather and season.

The semantic world state is authoritative. A shader, particle effect or animation cannot independently decide that a case-critical trace has deteriorated. Scenario-defined visibility, snow cover and other relevant conditions must be reflected consistently in presentation.

### 11.3 Surface evidence and environmental changes

Physical evidence such as defined footprints, tyre traces or other case-specific surface details may require a combination of decal, material, geometry or other presentation resources.

An ordinary ambience effect must not accidentally create or erase an authoritative evidence item. A relevant trace's appearance, state, history, size and availability are determined by the scenario and world state.

When deterioration occurs under specified rules, the visual representation should reflect the current physical state. A previously acquired photograph or record retains its earlier meaning.

---

## 12. Textures, materials and 2D content

### 12.1 Texture production

Shared textures should support the approved stylisation, plausible material scale and repeatable use across the town.

**Proposed:** begin with a small consistent material library covering typical Swedish building facades, roofs, windows, pavement, asphalt, wood, paint, common fabrics and indoor surfaces.

Depending on asset needs, material inputs may include base colour, roughness, normal detail and other appropriate channels. Define the selected physically based or simplified material workflow in the reference scene.

Use a consistent colour-management policy and distinguish colour textures from non-colour data maps. Document intended tiling scale, orientation, channel interpretation and import settings.

Texture candidates generated from images must be reviewed for:

- Unwanted perspective, baked lighting or shadows.
- Repeating seams and inconsistent scale.
- Unintended lettering, patterns, watermarks and other artefacts.
- Material coherence with neighbouring assets.
- Appropriate quality at the intended camera distance.
- Compatibility between any associated texture maps.

Do not assume a generated image contains physically accurate material maps. Create, derive or correct the required maps deliberately and test them under multiple lighting conditions.

The exact resolution classes, compression settings, mipmap policy, texture packing and normal-map conventions are open until the target rendering and import workflow is tested.

### 12.2 Signs, labels and Swedish text

Fictional shopfronts, street signs, building names, product labels, notices and similar graphics should support the Swedish setting.

Text that must be accurate should come from authoritative written content and reviewed layouts. Image generation can supply decorative elements, background textures and composition references, but generated text should not be trusted to reproduce critical names, dates, numbers or spelling accurately.

Use correct Swedish characters and period-appropriate visual design. Historical signage and instance-specific addresses should be bound to the corresponding location and content revision.

Avoid unique shop names or case-relevant addresses baked into a reusable facade texture when they should vary by instance.

### 12.3 Investigation documents and photographs

Readable notes, letters, records, receipts, newspapers, photographs, reports and related resources can be critical to the mystery.

An authoritative document definition must remain separate from its presentation. Its text, dates, names and other meaningful details must not be changed by uncontrolled image generation or lost when a graphical resource is revised.

**Proposed:** build reusable layouts and rendering mechanisms for reviewed Swedish text. Decorative document surfaces, borders, handwriting styles and other components may be produced with assistance and validated. Preserve any case-critical visual characteristics, such as a genuinely relevant mark or signature, through explicit authored resources.

The player must be able to inspect material with sufficient clarity. A close-view presentation may use a higher-resolution image or an appropriate readable representation when the object is normally shown at a distance.

An in-place readable note must not automatically become acquired information merely because the UI displays it. The evidence system controls photography, collection, copying and record continuity.

A photograph acquired in play must retain its historical content or an equivalent verified representation. It must not be reconstructed from unrelated later asset states as if it were the original acquired photograph.

### 12.4 Interface and visual accessibility

The investigation interface should use clear Swedish labels and readable visual presentation. Evidence categories, documents, event logs and character records must be accessible without relying solely on subtle texture details or visual colour distinctions.

This does not mean automatically revealing which objects or information establish the solution. Necessary interface access and ordinary legibility are distinct from solution guidance.

The final user-interface visual design and accessibility settings are separate specifications.

---

## 13. Sound and voice resources

The visual asset pipeline should accommodate the game's intended audio resources without assuming that sophisticated speech animation or all audio features are required at the first milestone.

Potential reusable audio families include footsteps, ordinary doors, vehicle activity and appropriate urban and environmental ambience.

**Proposed:** organise ordinary sound resources by semantic event and relevant material/context rather than attaching unique sounds to every model instance.

Speech recognition and speech output are long-term local Swedish capabilities specified in [AI Design](ai-design.md). The first proven text-dialogue implementation does not require full voice production.

Character speech, recording and transcription are grounded in the actual interview and its information state. Presentation resources must not independently invent or overwrite authoritative interview contents.

Audio files, voices and generated or recorded material should have documented provenance and suitable usage permissions. The exact audio formats and voice-selection strategy remain open.

---

## 14. Performance and technical quality

### 14.1 Budget the combined game

Rendering is only one part of the application. The town also requires simulation, navigation, animation, data loading, investigative systems and local AI inference. Later local speech recognition and speech output can add further resource demands.

A visually attractive empty reference street does not establish that the full game can run acceptably with people and an active interview.

**Proposed:** benchmark the reference environment with representative movement, NPC presentation and local dialogue processing before setting definitive production budgets.

Measure relevant conditions such as:

- Frame time and responsiveness during normal exploration.
- GPU and system memory use and pressure during local inference.
- Asset loading and scene-transition cost.
- Animation and rendering cost with representative background people and traffic.
- Detail readability and interaction near the player.
- Resource use under a representative night or weather configuration.
- Impact of longer interviews and later speech processing.

The target hardware profile, minimum requirements, graphics settings, resolution and frame-rate targets are open. Different rendering configurations may be needed for different supported hardware, provided case-relevant observations remain sufficiently available.

### 14.2 Optimisation strategy

**Proposed:** use appropriate combinations of modular reuse, shared materials, reasonable texture resolution, instancing, visibility management, simplified distant geometry, selective animation detail and scene-loading strategies.

Exact use of level-of-detail variants, occlusion, batching, lighting, shadows and streaming should follow measurements rather than prematurely selecting every possible optimisation technique.

Do not visually simplify a case-critical feature in a way that removes an intended observation while the player is within its supported observation context.

Visual unloading must not remove persistent entities, change ownership or skip required world events. World identity and simulation continuity remain independent of whether the 3D model is currently rendered.

### 14.3 Asset-family budget sheet

**Proposed:** after the reference prototypes, define practical initial targets per asset class, including when applicable:

- Geometry and material complexity.
- Supported texture resolution classes and memory usage.
- Rig, animation and skinning constraints.
- Need for alternative representations or simplified collision.
- Instancing and repetition expectations.
- Expected number of simultaneously visible instances.
- Required close-inspection fidelity.

Maintain budgets as versioned production guidelines. Revise them based on measured results, not arbitrary detail targets borrowed from a different game.

---

## 15. Asset organisation, rights and release management

### 15.1 Source and runtime organisation

The asset pipeline complements the logical package structure in [Content Format](content-format.md).

**Proposed illustrative organisation:**

```text
asset-source/
  references/
  buildings/
  characters/
  clothing/
  vehicles/
  furniture/
  vegetation/
  textures/
  documents/
  audio/
tools/
  asset-production/
  asset-validation/
content/
  assets/
    buildings/
    characters/
    clothing/
    vehicles/
    objects/
    environment/
    documents/
    audio/
  catalogues/
tests/
  asset-fixtures/
  asset-validation/
```

This is not a final repository layout. Choose the exact separation in the technical architecture and repository specification.

Use stable names/IDs rather than relying on arbitrary export filenames. Keep generated caches and replaceable build output separate from authoritative source material and versioned distribution packages.

Large binary files may require a suitable repository or artifact-storage strategy. Do not commit unnecessary duplicates or discard editable masters simply to reduce repository size. Storage, Git LFS or an alternative policy remain open and should be decided before significant binary asset production.

### 15.2 Provenance and usage rights

Maintain an asset register sufficient to identify the source, creator or production method, relevant edits, approval status and usage conditions of published assets.

For AI-assisted content, record the relevant generation provenance and review status where useful for later corrections or verification. For third-party resources, verify that the terms permit the intended use and distribution, including any required attribution.

Do not use extracted proprietary game assets, unapproved copyrighted characters, copied commercial artwork or unnecessary real personal information. Prefer original fictional signage, documents and recognisable but original Swedish-inspired town assets.

A visually convincing candidate with unclear usage rights is not automatically suitable for a release. Exact distribution and licence-review procedures should be established when external content is selected.

### 15.3 Versioned catalogue expansion

An approved asset is published under a stable identity and revision and is referenced through the relevant content catalogue.

New catalogue entries do not automatically replace existing persistent people, vehicles, clothing or possessions.

An active investigation must retain its established compatible asset and catalogue revisions. Content installed later is considered only at the permitted case boundary or new career initialisation.

Where a visual revision changes anything relevant to a historical observation, physical dimension, room layout, object identity or evidence presentation, it must be handled under the content compatibility policy rather than as an unnoticed cosmetic substitution.

Previous records and acquired photographs must continue to refer to the actual historical information they captured.

---

## 16. Production planning and development milestones

Asset production should follow the game's progressive world expansion and the starter specification's explicit development milestones. It must not become an independent effort to model the complete future city before the core game is functional.

### 16.1 Proposed production sequence

| Milestone | Representative work | Completion criterion |
| --- | --- | --- |
| Asset pipeline foundation | Scale tests, basic mesh exports, shared material and metadata conventions, representative import and validation. | Reproducible source-to-Godot workflow for a small simple asset set. |
| Playable visual reference | Street corner, shopfront, pavement, tree, parked car, character and representative material palette. | Owner-approved visual direction and usable scene at the gameplay camera. |
| Interaction reference | Small accessible interior, door, furniture and ordinary readable/inspectable objects. | Compatible collision, movement, inspection and source-reading presentation. |
| Character assembly proof | Limited body/hair/clothing set, compatible rig, walking/idle animations, indoor/outdoor outfit change. | Repeatable valid character combinations and semantic appearance persistence. |
| Case 1 production | Initial town-centre components, required landmarks, accessible case interiors, ordinary objects and required character/vehicle assets. | Coherent playable investigation with living-world ambience and validated critical assets. |
| Catalogue growth and reuse | Additional furniture, clothing, hair, vehicles, seasonal variants, buildings and presentation resources. | New assets are integrated primarily through reusable content and metadata rather than bespoke code. |
| Later geographical expansion | Adjoining blocks, interiors of known buildings and future locations planned across several mysteries. | Existing identities and content references persist as compatible new world content is added. |

These groupings are proposed production dependencies, not the final task order. Some work can be done in parallel with the engine prototypes, but approval gates should minimise costly large-scale rework.

### 16.2 Initial town asset scope

Use [World Model](world-model.md) §11 for the initial geography, landmark list, optional railway station and gradual expansion principle. M07 approves the actual asset register; not every landmark needs an accessible interior. Prioritise investigation-required interiors and credible ordinary surroundings.

Select a manageable number of representative models and variants, not an exhaustive Swedish vehicle fleet, comprehensive wardrobe catalogue, all tree species or all architectural periods. When a later case reuses established locations, production capacity can deepen existing interiors or model nearby blocks for future cases. Plan larger districts incrementally rather than requiring their entire asset inventories at once.

### 16.3 Asset planning records

**Proposed:** maintain a content roadmap or production register recording:

- Needed asset families and specific assets.
- Where they are required and which cases may reuse them.
- Whether an acceptable existing variant is available.
- Source/approval status and dependencies.
- Intended milestone and priority.
- Required historical variants and possible future extensions.

This helps allocate work between content generation, manual review and Kiro implementation. The exact case narrative and clues remain in protected mystery content rather than being exposed unnecessarily in a public asset list.

---

## 17. Asset acceptance conditions

The overall starter specification should connect these requirements to explicit tasks and milestones. The acceptance conditions describe intended behaviour across the lifetime of the game; some require later gameplay features.

| Check | Expected outcome |
| --- | --- |
| Export and reimport a representative model through the documented workflow. | Scale, orientation, material mapping and intended visible shape remain correct. |
| Compare character, door, stairs, vehicle and furniture dimensions. | They share a coherent metric scale and support the intended interactions. |
| Assemble a street corner from the approved kit. | Modular components join convincingly and the style matches the reference. |
| Visit two buildings sharing a template. | They have distinct addresses, occupancy and relevant instance-specific content. |
| Add an interior to an existing exterior-only building. | The building preserves its identity and compatible geometry and entrance mapping. |
| Navigate a representative accessible interior. | Required doors, stairs and paths work; ordinary furnishings do not obstruct necessary access. |
| Generate several supported character combinations. | Their appearances remain coherent, animations work and clothing fits within accepted tolerances. |
| Remove an outdoor coat during an appropriate indoor transition. | The character has a coherent indoor appearance and the garment remains the correct individual possession. |
| Add new clothing or hairstyle assets. | Previously established people and wardrobes retain their relevant identities and appearances. |
| Revisit a known character in a subsequent mystery. | They remain recognisable, subject to legitimate dated appearance changes. |
| Change a tree's seasonal representation. | Its identity, placement and relevant spatial relationships remain consistent. |
| Apply a supported weather or time-of-day change. | Presentation reflects the authoritative world conditions without independently altering evidence. |
| Inspect an ordinary document and a relevant document. | Comparable resources are legible and visually coherent; relevance is not exposed by production quality alone. |
| Read an uncollected note. | Its display does not automatically register a preserved copy. |
| Update the source object after a photograph is acquired. | The acquired record preserves its earlier content and context. |
| Use a shared vehicle model for several individual cars. | Their identities, registrations, instance colours and locations remain distinct. |
| Load a case requiring a missing critical visual resource. | Validation prevents incompatible play rather than substituting an unrelated asset. |
| Install a new asset catalogue during a case. | Existing scene resources and catalogue choices remain compatible with the case's established content revision. |
| Test the reference scene with local dialogue inference. | Rendering, input and investigation interactions meet the agreed measurable performance targets. |
| Review the approved asset pack. | Sources, resource mappings, provenance and relevant approval status are present. |

In addition, the owner should visually review representative combinations in-game. Machine-readable assets that pass structural import validation may still be stylistically inconsistent, unreadable or inappropriate for the intended setting.

---

## 18. Open decisions and subsequent specifications

The following decisions should be addressed through early prototypes and technical planning:

- Pinned Blender and Godot versions and exact source/export/import conventions.
- Metric grid, pivot, attachment, material-slot, scene and navigation conventions.
- Final texture workflow, map types, resolution classes, compression and colour management.
- Approved reference scene, style guide and supported level-of-detail treatment.
- Character rig, body and facial variation strategy, garment compatibility and animation scope.
- Required initial catalogue sizes for people, clothing, vehicles, furniture, vegetation and building modules.
- Performance targets, target hardware, rendering settings and resource budgets shared with local AI.
- Exact weather, season, lighting and vegetation rendering strategy.
- Document and photograph presentation and preservation details.
- Source storage, repository and large-binary asset policy.
- Asset production automation, validation tools and integration workflow.
- Audio resource formats, acceptance and future local Swedish voice integration.
- Review workflow, licence conditions and trust model for future third-party assets.

The forthcoming technical architecture and development roadmap should establish the concrete toolchain, supported integration contracts and dependencies between systems. The starter specification should explicitly require early verification of reusable asset workflows rather than defer fundamental scale, rig or import decisions until a large city and numerous characters have already been produced.

**The essential invariant is that the project can continuously add coherent, compatible assets and expand its town without rebuilding the entire world, replacing established characters, invalidating a mystery or overwhelming the development and runtime budgets.**
