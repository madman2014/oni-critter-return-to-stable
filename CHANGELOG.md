# Changelog

## v0.1.3

Adds dynamic full-buff detection across reachable stables, proactive exit and idle reentry exclusion. Preserves previous return behavior and native non-idle services, with shared 36-query budget, four incoming slots and 60-second timeout. User-confirmed in-game functional test; 69 offline assertions passed. Dedicated shearing/milking save validation remains pending.

## v0.1.2

First public experimental release. Includes v0.1.0 grooming/condo/drinking return behaviour and v0.1.1 shearing/milking demand detection. Increases candidate path checks to 36, in-flight visits per stable to 4, and timeout to 60 seconds. The user confirmed the buff-building in-game tests; shearing and milking remain unverified in actual saves. 44 offline policy assertions passed.

## v0.1.1 (local candidate)

Add vanilla shearing and milking stations using native readiness predicates and chore eligibility; preserve the existing buff services.

## v0.1.0 (local test)

Initial idle movement destination selection, reachability checks and bounded arrival tracking.
