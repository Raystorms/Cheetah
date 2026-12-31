// The two cards share a name but have different scripts and local IDs. The default card
// must pass neither type test. The Guard inherits the initializer for the missing bonus.
#include "game.h"
#include "purr_test.h"

static purr_world world;

PURR_TEST(asset_family_keeps_the_concrete_row)
{
    purr_world_init(&world, 1.0f / 30.0f);
    for (int tick = 0; tick < 3; tick++) purr_world_tick(&world);
    int decks = 0;
    for (uint32_t i = 0; i < world.entities.next_unused; i++) {
        const purr_entity e = purr_entity_in_slot(&world.entities, i);
        if (!purr_has_Deck(&world, e)) continue;
        const Deck deck = purr_get_Deck(&world, e);
        decks++;
        PURR_CHECK(deck.first == Card_Twin);
        PURR_CHECK(deck.score == (11 + 5 + 2) + (8 + 6 + 1) + 100 + 1000 + 2000 + 3000 + 10000);
    }
    PURR_CHECK(decks == 1);
    purr_world_free(&world);
}
