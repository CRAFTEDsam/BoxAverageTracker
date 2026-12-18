// ============================================================================
//  cycle_tracker.gsc  -  Black Ops 1 Zombies (Plutonium T5)
//
//  Two separate parts:
//
//  A) LIVE TRACKER (HUD + live status file)
//     Built ONLY from things the player can see: which powerup dropped, which
//     weapon / teddy came out of the box, fire sale, power, Quick Revive
//     bought (solo), players down, Death Machine active. Plus the game's
//     documented drop rules. Carpenter (needs 5 fully torn-down windows) is
//     treated as UNKNOWN at every drop: always possible, and only ruled out
//     when the drops themselves prove it was used up or skipped. It never reads the
//     shuffled cycle list, the cycle index or level.chest_accessed.
//
//     Skips: when a drop happens, any unseen powerup that is not allowed at
//     that moment (fire sale before a box move, Death Machine before power,
//     carpenter possibly, ...) MAY have been thrown away for the
//     rest of the cycle. The tracker keeps every possible "what has been used
//     up this cycle" case and shows what is possible across all of them.
//
//  B) END-OF-GAME LOG
//     Observed events (drops, box hits, moves) written ONLY on "end_game".
//     Ground truth (real cycle lists, positions, skips) is added only when
//     level.ct_log_truth is set; see main() for why it is off by default.
//
//  Safety rules for both parts:
//    - Never calls a random function: the game's RNG is untouched.
//    - Never uses replacefunc and never writes a game variable.
//    - Never sends a notify the stock scripts listen for.
//
//  Install:     %localappdata%\Plutonium\storage\t5\scripts\sp\zom\cycle_tracker.gsc
//  Live status: %localappdata%\Plutonium\storage\t5\scriptdata\cycle_tracker_live.txt
//  Game log:    %localappdata%\Plutonium\storage\t5\scriptdata\cycle_tracker_<map>_<n>.txt
// ============================================================================

main()
{
	if ( GetDvar( #"zombiemode" ) != "1" )
		return;

	level.ct_show_hud    = true;   // false = no in-game HUD
	level.ct_live_file   = true;   // false = no live status file (for an external app)

	// Ground truth in the end-of-game log (real cycle lists, cycle positions,
	// hidden skips). OFF by default: in BO1 solo, letting the Game Over
	// screen play out pre-saves the next game's FIRST drop cycle and FIRST
	// box location cycle, so a log written at game over would reveal hidden
	// information about the next attempt. Only turn this on for testing the
	// tracker, never in runs you submit.
	level.ct_log_truth   = false;

	level thread ct_init();
}

ct_init()
{
	level endon( "end_game" );

	// Wait for the stock powerup system. Read-only polling.
	while ( !isdefined( level.zombie_powerup_array ) || !isdefined( level.zombie_powerup_index )
		|| !isdefined( level.flag ) || !isdefined( level.flag[ "begin_spawning" ] ) || !level.flag[ "begin_spawning" ] )
	{
		wait 0.05;
	}

	// ---- B) ground-truth log state (never shown during play) ----
	level.ct_lines        = [];
	level.ct_cycles       = [];
	level.ct_cycle_notes  = [];
	level.ct_start_time   = GetTime();
	level.ct_drop_num     = 0;
	level.ct_box_hits     = 0;
	level.ct_prev_array   = ct_copy_array( level.zombie_powerup_array );
	level.ct_prev_index   = level.zombie_powerup_index;
	ct_store_cycle( "start of game" );

	players = GetPlayers();
	ct_log( "TRACKER START  map=" + level.script + "  players=" + players.size );

	// ---- A) observable model ----
	ct_obs_init();

	level thread ct_write_on_end();
	level thread ct_watch_rounds();
	level thread ct_watch_drops();
	level thread ct_watch_box();
	level thread ct_watch_conditions();

	if ( level.ct_show_hud )
		level thread ct_hud_init();
	if ( level.ct_live_file )
		level thread ct_live_file_loop();
}

// ============================================================================
//  A) OBSERVABLE MODEL
// ============================================================================
ct_obs_init()
{
	// Which powerups a map can drop is public per-map knowledge. Build the
	// pool in a FIXED order so nothing about the game's shuffle leaks.
	canonical = [];
	canonical[ canonical.size ] = "insta_kill";
	canonical[ canonical.size ] = "double_points";
	canonical[ canonical.size ] = "full_ammo";
	canonical[ canonical.size ] = "nuke";
	canonical[ canonical.size ] = "carpenter";
	canonical[ canonical.size ] = "fire_sale";
	canonical[ canonical.size ] = "minigun";
	canonical[ canonical.size ] = "all_revive";

	level.ct_obs_pool = [];
	for ( i = 0; i < canonical.size; i++ )
	{
		if ( ct_in_array( level.zombie_powerup_array, canonical[ i ] ) )
			level.ct_obs_pool[ level.ct_obs_pool.size ] = canonical[ i ];
	}
	for ( i = 0; i < level.zombie_powerup_array.size; i++ )
	{
		name = level.zombie_powerup_array[ i ];
		if ( ct_is_regular_powerup( name ) && !ct_in_array( level.ct_obs_pool, name ) )
			level.ct_obs_pool[ level.ct_obs_pool.size ] = name;
	}

	// Public map rule: Shangri-La has no nuke / fire sale in round 1.
	if ( level.script == "zombie_temple" && level.round_number <= 1 )
	{
		level.ct_obs_pool = ct_array_remove( level.ct_obs_pool, "nuke" );
		level.ct_obs_pool = ct_array_remove( level.ct_obs_pool, "fire_sale" );
	}

	// Hypotheses: each one is an array of 0/1 per pool slot meaning "used up
	// in the current cycle" (dropped or skipped). Start of game = fresh cycle.
	level.ct_hyps = [];
	level.ct_hyps[ 0 ] = ct_zero_hyp( level.ct_obs_pool.size );

	level.ct_obs_round_drops = 0;
	level.ct_obs_box_hits    = 0;
	level.ct_obs_loc_hits    = 0;     // hits at current spot, fire sale hits excluded
	level.ct_obs_box_moves   = 0;
	level.ct_obs_cond_sig    = "";
}

// Types get_valid_powerup() never gives as a regular drop.
ct_is_regular_powerup( name )
{
	switch ( name )
	{
		case "bonfire_sale":
		case "free_perk":
		case "tesla":
		case "random_weapon":
		case "bonus_points_player":
		case "bonus_points_team":
		case "lose_points_team":
		case "lose_perk":
		case "empty_clip":
			return false;
	}
	return true;
}

// Public map rule: Shangri-La appends nuke + fire sale to the list from
// round 2. Appended entries are still ahead in the current cycle.
ct_obs_apply_map_rules()
{
	if ( level.script == "zombie_temple" && level.round_number > 1 )
	{
		ct_obs_add_to_pool( "nuke" );
		ct_obs_add_to_pool( "fire_sale" );
	}
}

ct_obs_add_to_pool( name )
{
	if ( ct_in_array( level.ct_obs_pool, name ) )
		return;
	level.ct_obs_pool[ level.ct_obs_pool.size ] = name;
	for ( h = 0; h < level.ct_hyps.size; h++ )
	{
		hyp = level.ct_hyps[ h ];
		hyp[ hyp.size ] = 0;    // not used up yet
		level.ct_hyps[ h ] = hyp;
	}
	level notify( "ct_hud_rebuild" );
}

// ---------------------------------------------------------------------------
//  Drop rules from get_valid_powerup() / minigun_no_drop(), evaluated on
//  things the player can see. Per pool slot:
//    1 = allowed right now, 0 = not allowed, 2 = unknown (carpenter)
// ---------------------------------------------------------------------------
ct_obs_eligibility()
{
	e = [];
	for ( i = 0; i < level.ct_obs_pool.size; i++ )
		e[ i ] = ct_obs_allowed( level.ct_obs_pool[ i ] );
	return e;
}

ct_obs_allowed( name )
{
	switch ( name )
	{
		case "fire_sale":
			// Not before the box has moved, not while a fire sale is on.
			if ( level.ct_obs_box_moves > 0 && !ct_is_true( level.zombie_vars[ "zombie_powerup_fire_sale_on" ] ) )
				return 1;
			return 0;

		case "minigun":
			if ( ct_obs_death_machine_allowed() )
				return 1;
			return 0;

		case "carpenter":
			// Needs 5 fully torn-down windows. Not tracked: always "maybe".
			return 2;

		case "all_revive":
			if ( ct_obs_players_down() > 0 )
				return 1;
			return 0;
	}
	return 1;
}

ct_obs_death_machine_allowed()
{
	players = GetPlayers();
	for ( i = 0; i < players.size; i++ )
	{
		if ( isdefined( players[ i ].zombie_vars ) && ct_is_true( players[ i ].zombie_vars[ "zombie_powerup_minigun_on" ] ) )
			return false;   // someone already has one
	}

	if ( ct_flag( "power_on" ) )
		return true;

	// Power off: only in solo, and only once Quick Revive has been bought.
	if ( ct_flag( "solo_game" ) )
		return isdefined( level.solo_lives_given ) && level.solo_lives_given > 0;

	return false;
}

ct_obs_players_down()
{
	n = 0;
	players = GetPlayers();
	for ( i = 0; i < players.size; i++ )
	{
		if ( players[ i ] maps\_laststand::player_is_in_laststand() )
			n++;
	}
	return n;
}

// Re-checks the visible conditions a few times a second and refreshes the
// tracker when any of them change (power on, QR bought, box moved, etc.).
ct_watch_conditions()
{
	level endon( "end_game" );
	for ( ;; )
	{
		e = ct_obs_eligibility();
		sig = "s";
		for ( i = 0; i < e.size; i++ )
			sig += e[ i ];

		if ( sig != level.ct_obs_cond_sig )
		{
			level.ct_obs_cond_sig = sig;
			level notify( "ct_hud_update" );
		}
		wait 0.25;
	}
}

// ---------------------------------------------------------------------------
//  Hypothesis update when the player sees a zombie-kill drop.
//  e = what was allowed at that moment (same frame as the game's pick).
// ---------------------------------------------------------------------------
ct_obs_on_regular_drop( name, e )
{
	level.ct_obs_round_drops++;

	if ( !ct_is_regular_powerup( name ) )
		return;

	if ( !ct_in_array( level.ct_obs_pool, name ) )
	{
		ct_obs_add_to_pool( name );   // seeing it proves it is in the pool
		e[ e.size ] = 1;
	}

	d = ct_index_of( level.ct_obs_pool, name );
	e[ d ] = 1;   // it dropped, so it was allowed
	n = level.ct_obs_pool.size;

	next = [];
	keys = [];

	for ( h = 0; h < level.ct_hyps.size; h++ )
	{
		used = level.ct_hyps[ h ];

		// Is anything still ahead in this cycle DEFINITELY allowed? (A
		// carpenter ahead might not be, so it does not rule out a wrap.)
		any_allowed_ahead = false;
		for ( i = 0; i < n; i++ )
		{
			if ( !used[ i ] && e[ i ] == 1 )
				any_allowed_ahead = true;
		}

		// Case 1: the drop came from this cycle. Entries still ahead that
		// were not (or maybe not) allowed may have been skipped on the way.
		if ( !used[ d ] )
		{
			maybe = [];
			for ( i = 0; i < n; i++ )
			{
				if ( i != d && !used[ i ] && e[ i ] != 1 )
					maybe[ maybe.size ] = i;
			}
			base = ct_copy_array( used );
			base[ d ] = 1;
			ct_add_subsets( base, maybe, next, keys );
			next = level.ct_tmp_next;
			keys = level.ct_tmp_keys;
		}

		// Case 2: nothing ahead was (definitely) allowed, so the game may
		// have skipped all of it, reshuffled, and this drop starts a new cycle.
		if ( !any_allowed_ahead )
		{
			maybe = [];
			for ( i = 0; i < n; i++ )
			{
				if ( i != d && e[ i ] != 1 )
					maybe[ maybe.size ] = i;
			}
			base = ct_zero_hyp( n );
			base[ d ] = 1;
			ct_add_subsets( base, maybe, next, keys );
			next = level.ct_tmp_next;
			keys = level.ct_tmp_keys;
		}
	}

	if ( next.size == 0 )
	{
		// Should not happen; means the model and the game disagree (e.g. a
		// boss/monkey drop). Start over from "new cycle, this drop first".
		reset = ct_zero_hyp( n );
		reset[ d ] = 1;
		next[ 0 ] = ct_normalize( reset );
	}

	level.ct_hyps = next;
}

// Adds base + every subset of `maybe` to the hypothesis list (deduplicated).
// Results are returned through level.ct_tmp_next / level.ct_tmp_keys because
// GSC passes arrays by value.
ct_add_subsets( base, maybe, next, keys )
{
	k = maybe.size;
	total = 1;
	for ( i = 0; i < k; i++ )
		total *= 2;

	for ( m = 0; m < total; m++ )
	{
		hyp = ct_copy_array( base );
		bits = m;
		for ( j = 0; j < k; j++ )
		{
			if ( bits % 2 == 1 )
				hyp[ maybe[ j ] ] = 1;
			bits = int( bits / 2 );
		}
		hyp = ct_normalize( hyp );
		key = ct_hyp_key( hyp );
		if ( !isdefined( keys[ key ] ) && next.size < 512 )
		{
			keys[ key ] = true;
			next[ next.size ] = hyp;
		}
	}

	level.ct_tmp_next = next;
	level.ct_tmp_keys = keys;
}

// The game reshuffles the moment the last entry is used, so "everything
// used up" is the same state as "fresh cycle".
ct_normalize( hyp )
{
	for ( i = 0; i < hyp.size; i++ )
	{
		if ( !hyp[ i ] )
			return hyp;
	}
	return ct_zero_hyp( hyp.size );
}

// ---------------------------------------------------------------------------
//  What the tracker shows, from the hypotheses + what is allowed right now.
//    state[i] = 2  can be the next drop
//               1  still to come this cycle but not allowed right now
//               0  used up (dropped or skipped) in every possible case
//  level.ct_obs_newcycle = "YES" / "MAYBE" / "NO" (next drop starts a cycle)
//  Carpenter (unknown) counts as possible, but never as certain.
// ---------------------------------------------------------------------------
ct_obs_view()
{
	n = level.ct_obs_pool.size;
	e = ct_obs_eligibility();

	state = [];
	for ( i = 0; i < n; i++ )
		state[ i ] = 0;

	fresh_sure = 0;
	fresh_maybe = 0;
	for ( h = 0; h < level.ct_hyps.size; h++ )
	{
		used = level.ct_hyps[ h ];

		definite_ahead = false;   // something ahead is surely allowed
		possible_ahead = false;   // something ahead might be allowed
		any_used = false;
		for ( i = 0; i < n; i++ )
		{
			if ( used[ i ] )
				any_used = true;
			else if ( e[ i ] == 1 )
			{
				definite_ahead = true;
				possible_ahead = true;
			}
			else if ( e[ i ] == 2 )
				possible_ahead = true;
		}

		if ( !any_used || !possible_ahead )
			fresh_sure++;
		if ( !any_used || !definite_ahead )
			fresh_maybe++;

		for ( i = 0; i < n; i++ )
		{
			if ( !used[ i ] )
			{
				if ( e[ i ] != 0 )
					state[ i ] = 2;
				else if ( state[ i ] < 1 )
					state[ i ] = 1;
			}
			else if ( !definite_ahead && e[ i ] != 0 )
			{
				state[ i ] = 2;   // a new cycle may start: anything allowed can come
			}
		}
	}

	if ( fresh_sure == level.ct_hyps.size )
		level.ct_obs_newcycle = "YES";
	else if ( fresh_maybe > 0 )
		level.ct_obs_newcycle = "MAYBE";
	else
		level.ct_obs_newcycle = "NO";

	level.ct_obs_state = state;
	level.ct_obs_allowed_now = e;
}

// A box hit the player saw. weapon is undefined for a teddy bear.
ct_obs_on_box_hit( weapon, fire_sale )
{
	level.ct_obs_box_hits++;

	if ( !isdefined( weapon ) )
	{
		if ( !fire_sale )
		{
			level.ct_obs_box_moves++;
			level.ct_obs_loc_hits = 0;
		}
		return;
	}

	// Stock rule: hits during a fire sale do not count toward a move.
	if ( !fire_sale )
		level.ct_obs_loc_hits++;
}

// Published teddy bear rules from treasure_chest_weapon_spawn(), applied to
// the player's own hit count. -1 = the box cannot move on this map.
ct_obs_teddy_chance()
{
	if ( GetDvar( #"magic_chest_movable" ) != "1" )
		return -1;

	if ( ct_is_true( level.zombie_vars[ "zombie_powerup_fire_sale_on" ] ) )
		return 0;

	n = level.ct_obs_loc_hits;
	if ( n < 4 )
		return 0;
	if ( level.ct_obs_box_moves == 0 && n >= 8 )
		return 100;
	if ( n < 8 )
		return 15;
	if ( n < 13 )
		return 30;
	return 50;
}

// ============================================================================
//  EVENT LISTENERS (feed both A and B)
// ============================================================================
ct_watch_rounds()
{
	level endon( "end_game" );
	for ( ;; )
	{
		level waittill( "start_of_round" );
		ct_log( "ROUND START" );
		level.ct_obs_round_drops = 0;
		ct_obs_apply_map_rules();
		level notify( "ct_hud_update" );
	}
}

// powerup_drop() sends "powerup_dropped" AFTER naming the powerup;
// specific_powerup_drop() (dog round max ammo, QED, etc.) sends it BEFORE.
// So a name at notify time = a zombie-kill drop, which the player can always
// tell apart from a scripted reward.
ct_watch_drops()
{
	level endon( "end_game" );
	for ( ;; )
	{
		level waittill( "powerup_dropped", powerup );

		from_kill = isdefined( powerup ) && isdefined( powerup.powerup_name );

		// A) same frame as the game's pick, so "allowed" matches what the
		// game checked.
		if ( from_kill )
		{
			ct_obs_on_regular_drop( powerup.powerup_name, ct_obs_eligibility() );
			level notify( "ct_hud_update" );
		}

		// B)
		cycle_info = ct_cycle_check();
		level.ct_drop_num++;
		level thread ct_finish_drop_log( powerup, cycle_info, level.ct_drop_num, from_kill );
	}
}

ct_finish_drop_log( powerup, cycle_info, drop_num, from_kill )
{
	waittillframeend;   // let specific_powerup_drop() name it

	name   = "unknown";
	origin = "?";
	if ( isdefined( powerup ) )
	{
		if ( isdefined( powerup.powerup_name ) )
			name = powerup.powerup_name;
		origin = ct_vec( powerup.origin );
	}

	count = "?";
	if ( isdefined( level.powerup_drop_count ) )
		count = level.powerup_drop_count;
	incr = "?";
	if ( isdefined( level.zombie_vars[ "zombie_powerup_drop_increment" ] ) )
		incr = int( level.zombie_vars[ "zombie_powerup_drop_increment" ] );
	src = "scripted";
	if ( from_kill )
		src = "zombie";

	if ( level.ct_log_truth )
		ct_log( "DROP #" + drop_num + "  " + name + "  (" + src + ")  " + cycle_info
			+ "  round_drops=" + count + "  next_increment=" + incr + "  at " + origin );
	else
		ct_log( "DROP #" + drop_num + "  " + name + "  (" + src + ")  at " + origin );
}

// B only: compares the live cycle list/index with what we saw last time.
ct_cycle_check()
{
	cur_array = level.zombie_powerup_array;
	cur_index = level.zombie_powerup_index;
	changed = !ct_arrays_equal( cur_array, level.ct_prev_array );

	if ( !changed && cur_index == level.ct_prev_index )
		return "[not from cycle]";

	cycle_n = level.ct_cycles.size;
	info = "";

	if ( !changed )
	{
		skipped = cur_index - level.ct_prev_index - 1;
		info = "[cycle " + cycle_n + " pos " + cur_index + "/" + cur_array.size;
		if ( skipped > 0 )
			info += "  skipped " + skipped;
		info += "]";
	}
	else
	{
		same_size = ( cur_array.size == level.ct_prev_array.size );
		if ( same_size && cur_index == 0 )
		{
			info = "[cycle " + cycle_n + " pos " + level.ct_prev_array.size + "/" + level.ct_prev_array.size + "  last of cycle]";
			ct_store_cycle( "reshuffle after drop #" + ( level.ct_drop_num + 1 ) );
		}
		else if ( same_size )
		{
			ct_store_cycle( "reshuffle during drop #" + ( level.ct_drop_num + 1 ) );
			info = "[cycle " + level.ct_cycles.size + " pos " + cur_index + "/" + cur_array.size + "  wrapped]";
		}
		else
		{
			ct_store_cycle( "list edited by map before drop #" + ( level.ct_drop_num + 1 ) );
			info = "[cycle " + level.ct_cycles.size + " pos " + cur_index + "/" + cur_array.size + "  list edited]";
		}
	}

	level.ct_prev_array = ct_copy_array( cur_array );
	level.ct_prev_index = cur_index;
	return info;
}

ct_store_cycle( note )
{
	level.ct_cycles[ level.ct_cycles.size ] = ct_copy_array( level.zombie_powerup_array );
	level.ct_cycle_notes[ level.ct_cycle_notes.size ] = note + "  (round " + level.round_number + ", " + ct_time() + ")";
}

// Box: treasure_chest_weapon_spawn() sets chest_origin.weapon_string (left
// undefined for a teddy bear), spawns the model the player sees, then sends
// chest_origin notify("randomization_done").
ct_watch_box()
{
	level endon( "end_game" );

	while ( !isdefined( level.chests ) )
		wait 0.05;

	for ( i = 0; i < level.chests.size; i++ )
		level.chests[ i ] thread ct_watch_chest();

	level thread ct_watch_box_moves();
}

ct_watch_chest()
{
	level endon( "end_game" );
	chest = self;

	while ( !isdefined( chest.chest_origin ) )
		wait 0.05;

	for ( ;; )
	{
		chest.chest_origin waittill( "randomization_done" );

		level.ct_box_hits++;
		hit = level.ct_box_hits;
		weapon = chest.chest_origin.weapon_string;
		fire_sale = ct_is_true( chest._box_opened_by_fire_sale );

		// A)
		ct_obs_on_box_hit( weapon, fire_sale );
		level notify( "ct_hud_update" );

		// B)
		who = "?";
		if ( isdefined( chest.chest_user ) && isdefined( chest.chest_user.playername ) )
			who = chest.chest_user.playername;
		where = "?";
		if ( isdefined( chest.script_noteworthy ) )
			where = chest.script_noteworthy;
		extra = "";
		if ( fire_sale )
			extra += "  FIRE SALE";
		if ( level.ct_log_truth && isdefined( level.chest_accessed ) )
			extra += "  game_hits_at_location=" + level.chest_accessed;
		if ( level.ct_log_truth && isdefined( level.chest_moves ) )
			extra += "  game_box_moves=" + level.chest_moves;

		if ( !isdefined( weapon ) )
		{
			ct_log( "BOX HIT #" + hit + "  TEDDY BEAR  by " + who + "  at " + where + extra );
			continue;
		}

		ct_log( "BOX HIT #" + hit + "  " + weapon + "  by " + who + "  at " + where + extra );
		chest thread ct_box_outcome( hit, weapon );
	}
}

ct_box_outcome( hit, weapon )
{
	level endon( "end_game" );
	chest = self;

	// Never send a game notify ourselves: the stock box code waits on
	// "weapon_grabbed" too. Wait for it OR our own private timeout.
	chest.chest_origin thread ct_timeout_notify( "ct_box_timeout", "weapon_grabbed", 30 );
	chest.chest_origin ct_waittill_either( "weapon_grabbed", "ct_box_timeout" );

	if ( ct_is_true( chest.timedOut ) )
		ct_log( "BOX HIT #" + hit + "  " + weapon + "  left in box (expired)" );
	else
		ct_log( "BOX HIT #" + hit + "  " + weapon + "  taken" );
}

ct_watch_box_moves()
{
	level endon( "end_game" );
	for ( ;; )
	{
		level waittill( "weapon_fly_away_end" );
		n = "?";
		if ( isdefined( level.chest_moves ) )
			n = level.chest_moves;
		ct_log( "BOX MOVE #" + n );
	}
}

// ============================================================================
//  A) HUD
//  Fixed text is set once per element and numbers use setValue, so the
//  game's string table cannot fill up. Each powerup is its own element and
//  only its colour changes:
//    green  = can be the next drop
//    orange = still to come this cycle, not allowed right now
//    grey   = used up this cycle
// ============================================================================
ct_hud_init()
{
	level endon( "end_game" );

	level.ct_hud_base_y = 100;
	level.ct_hud_line   = 11;
	level.ct_hud_static = [];
	level.ct_hud_values = [];

	ct_hud_row( 0, "DROP CYCLE", undefined );

	// One element per possible answer so the text never changes.
	level.ct_hud_nc = [];
	labels = [];
	labels[ "YES" ]   = "Next drop starts a new cycle";
	labels[ "MAYBE" ] = "Next drop MAY start a new cycle";
	labels[ "NO" ]    = "Next drop is from this cycle";
	keys = GetArrayKeys( labels );
	for ( i = 0; i < keys.size; i++ )
	{
		e = ct_hud_elem( 4, ct_hud_y( 1 ) );
		e SetText( labels[ keys[ i ] ] );
		e.alpha = 0;
		level.ct_hud_nc[ keys[ i ] ] = e;
	}

	ct_hud_row( 2, "Drops this round (max 4)", "round_drops" );
	ct_hud_row( 3, "green=can be next  orange=not allowed yet  grey=used", undefined );

	level.ct_hud_pool = [];
	level.ct_hud_pool_names = [];
	ct_hud_build_pool();

	level thread ct_hud_rebuild_loop();

	for ( ;; )
	{
		ct_hud_refresh();
		level waittill( "ct_hud_update" );
	}
}

ct_hud_rebuild_loop()
{
	level endon( "end_game" );
	for ( ;; )
	{
		level waittill( "ct_hud_rebuild" );
		ct_hud_build_pool();
		level notify( "ct_hud_update" );
	}
}

ct_hud_build_pool()
{
	for ( i = 0; i < level.ct_hud_pool.size; i++ )
		level.ct_hud_pool[ i ] Destroy();
	level.ct_hud_pool = [];
	level.ct_hud_pool_names = [];

	for ( i = 0; i < level.ct_obs_pool.size; i++ )
	{
		e = ct_hud_elem( 10, ct_hud_y( 4 + i ) );
		e SetText( ct_pretty( level.ct_obs_pool[ i ] ) );
		level.ct_hud_pool[ i ] = e;
		level.ct_hud_pool_names[ i ] = level.ct_obs_pool[ i ];
	}

	b = 5 + level.ct_obs_pool.size;
	ct_hud_row( b,     "MYSTERY BOX",             undefined );
	ct_hud_row( b + 1, "Total hits",              "box_hits" );
	ct_hud_row( b + 2, "Hits at this spot",       "loc_hits" );
	ct_hud_row( b + 3, "Box moves",               "box_moves" );
	ct_hud_row( b + 4, "Teddy chance next hit %", "teddy" );
}

ct_hud_row( row, text, key )
{
	y = ct_hud_y( row );

	if ( !isdefined( level.ct_hud_static[ text ] ) )
	{
		e = ct_hud_elem( 4, y );
		e SetText( text );
		level.ct_hud_static[ text ] = e;
	}
	else
	{
		level.ct_hud_static[ text ].y = y;
	}

	if ( !isdefined( key ) )
		return;

	if ( !isdefined( level.ct_hud_values[ key ] ) )
	{
		v = ct_hud_elem( 160, y );
		v SetValue( 0 );
		level.ct_hud_values[ key ] = v;
	}
	else
	{
		level.ct_hud_values[ key ].y = y;
	}
}

ct_hud_refresh()
{
	ct_obs_view();

	keys = GetArrayKeys( level.ct_hud_nc );
	for ( i = 0; i < keys.size; i++ )
	{
		if ( keys[ i ] == level.ct_obs_newcycle )
			level.ct_hud_nc[ keys[ i ] ].alpha = 1;
		else
			level.ct_hud_nc[ keys[ i ] ].alpha = 0;
	}

	level.ct_hud_values[ "round_drops" ] SetValue( level.ct_obs_round_drops );
	level.ct_hud_values[ "box_hits" ]    SetValue( level.ct_obs_box_hits );
	level.ct_hud_values[ "loc_hits" ]    SetValue( level.ct_obs_loc_hits );
	level.ct_hud_values[ "box_moves" ]   SetValue( level.ct_obs_box_moves );

	chance = ct_obs_teddy_chance();
	if ( chance < 0 )
	{
		level.ct_hud_values[ "teddy" ].alpha = 0;
	}
	else
	{
		level.ct_hud_values[ "teddy" ].alpha = 1;
		level.ct_hud_values[ "teddy" ] SetValue( chance );
	}

	for ( i = 0; i < level.ct_hud_pool.size; i++ )
	{
		e = level.ct_hud_pool[ i ];
		s = level.ct_obs_state[ i ];
		if ( s == 2 )
		{
			e.alpha = 1;
			e.color = ( 0.55, 1, 0.55 );
		}
		else if ( s == 1 )
		{
			e.alpha = 1;
			e.color = ( 1, 0.6, 0.2 );
		}
		else
		{
			e.alpha = 0.3;
			e.color = ( 1, 1, 1 );
		}
	}
}

ct_hud_elem( x, y )
{
	e = NewHudElem();
	e.alignX = "left";
	e.alignY = "top";
	e.horzAlign = "user_left";
	e.vertAlign = "user_top";
	e.x = x;
	e.y = y;
	e.fontScale = 1.2;
	e.alpha = 1;
	e.color = ( 1, 1, 1 );
	e.foreground = true;
	e.hidewheninmenu = true;
	e.sort = 1;
	return e;
}

ct_hud_y( row )
{
	return level.ct_hud_base_y + ( row * level.ct_hud_line );
}

ct_pretty( name )
{
	switch ( name )
	{
		case "nuke":          return "Nuke";
		case "insta_kill":    return "Insta-Kill";
		case "double_points": return "Double Points";
		case "full_ammo":     return "Max Ammo";
		case "carpenter":     return "Carpenter";
		case "fire_sale":     return "Fire Sale";
		case "minigun":       return "Death Machine";
		case "all_revive":    return "Revive All";
	}
	return name;
}

// ============================================================================
//  A) Live status file for an external app (e.g. a Drop Cycle panel in
//  BoxAverageTracker). Contains exactly what the HUD shows, nothing more.
//  Format: one "key=value" per line; "state=live" while playing and
//  "state=ended" after game over; powerups as "drop.<name>=next|later|used".
// ============================================================================
ct_live_file_loop()
{
	level endon( "end_game" );
	for ( ;; )
	{
		ct_obs_view();
		chance = ct_obs_teddy_chance();

		f = fs_fopen( "cycle_tracker_live.txt", "write" );
		if ( isdefined( f ) )
		{
			fs_write( f, "state=live\n" );
			fs_write( f, "map=" + level.script + "\n" );
			fs_write( f, "round=" + level.round_number + "\n" );
			fs_write( f, "new_cycle_next=" + level.ct_obs_newcycle + "\n" );
			fs_write( f, "round_drops=" + level.ct_obs_round_drops + "\n" );
			for ( i = 0; i < level.ct_obs_pool.size; i++ )
			{
				s = "used";
				if ( level.ct_obs_state[ i ] == 2 )
					s = "next";
				else if ( level.ct_obs_state[ i ] == 1 )
					s = "later";
				fs_write( f, "drop." + level.ct_obs_pool[ i ] + "=" + s + "\n" );
			}
			fs_write( f, "box_hits=" + level.ct_obs_box_hits + "\n" );
			fs_write( f, "box_hits_here=" + level.ct_obs_loc_hits + "\n" );
			fs_write( f, "box_moves=" + level.ct_obs_box_moves + "\n" );
			fs_write( f, "teddy_chance=" + chance + "\n" );
			fs_fclose( f );
		}

		level waittill( "ct_hud_update" );
	}
}

// ============================================================================
//  B) Output: only after the game is over
// ============================================================================
ct_write_on_end()
{
	level waittill( "end_game" );

	// Tell an external app this game is over so it stops showing it.
	if ( level.ct_live_file )
	{
		lf = fs_fopen( "cycle_tracker_live.txt", "write" );
		if ( isdefined( lf ) )
		{
			fs_write( lf, "state=ended\n" );
			fs_fclose( lf );
		}
	}

	ct_log( "GAME OVER  (round " + level.round_number + ")" );

	base = "cycle_tracker_" + level.script + "_";
	n = 1;
	while ( n < 10000 && fs_testfile( base + n + ".txt" ) )
		n++;
	path = base + n + ".txt";

	f = fs_fopen( path, "write" );
	if ( !isdefined( f ) )
		return;

	fs_write( f, "BO1 Zombies cycle tracker log\n" );
	fs_write( f, "Written at game end. The live tracker used visible events only.\n" );
	if ( level.ct_log_truth )
		fs_write( f, "TEST MODE: includes hidden cycle data. Do not use for submitted runs.\n" );
	fs_write( f, "\n" );

	fs_write( f, "=== EVENTS ===\n" );
	for ( i = 0; i < level.ct_lines.size; i++ )
		fs_write( f, level.ct_lines[ i ] + "\n" );

	if ( !level.ct_log_truth )
	{
		fs_fclose( f );
		return;
	}

	fs_write( f, "\n=== ACTUAL DROP CYCLE LISTS (in game order) ===\n" );
	fs_write( f, "Entries that could not drop at the time were skipped: see 'skipped N'.\n\n" );
	for ( i = 0; i < level.ct_cycles.size; i++ )
	{
		line = "Cycle " + ( i + 1 ) + " (" + level.ct_cycle_notes[ i ] + "): ";
		list = level.ct_cycles[ i ];
		for ( j = 0; j < list.size; j++ )
		{
			if ( j > 0 )
				line += ", ";
			line += list[ j ];
		}
		fs_write( f, line + "\n" );
	}

	cur = "Live list at game end (index " + level.zombie_powerup_index + "): ";
	for ( j = 0; j < level.zombie_powerup_array.size; j++ )
	{
		if ( j > 0 )
			cur += ", ";
		cur += level.zombie_powerup_array[ j ];
	}
	fs_write( f, cur + "\n" );

	fs_fclose( f );
}

// ============================================================================
//  Helpers (no RNG, no game state writes)
// ============================================================================
ct_log( text )
{
	if ( !isdefined( level.ct_lines ) )
		return;
	level.ct_lines[ level.ct_lines.size ] = "[" + ct_time() + "] R" + level.round_number + "  " + text;
}

ct_time()
{
	ms = GetTime() - level.ct_start_time;
	s = int( ms / 1000 );
	m = int( s / 60 );
	s = s % 60;
	if ( s < 10 )
		return m + ":0" + s;
	return m + ":" + s;
}

ct_vec( v )
{
	if ( !isdefined( v ) )
		return "?";
	return "(" + int( v[0] ) + ", " + int( v[1] ) + ", " + int( v[2] ) + ")";
}

ct_flag( name )
{
	return isdefined( level.flag ) && isdefined( level.flag[ name ] ) && level.flag[ name ];
}

ct_zero_hyp( n )
{
	h = [];
	for ( i = 0; i < n; i++ )
		h[ i ] = 0;
	return h;
}

ct_hyp_key( h )
{
	k = "k";
	for ( i = 0; i < h.size; i++ )
		k += h[ i ];
	return k;
}

ct_copy_array( a )
{
	b = [];
	for ( i = 0; i < a.size; i++ )
		b[ i ] = a[ i ];
	return b;
}

ct_array_remove( a, v )
{
	b = [];
	for ( i = 0; i < a.size; i++ )
	{
		if ( a[ i ] != v )
			b[ b.size ] = a[ i ];
	}
	return b;
}

ct_arrays_equal( a, b )
{
	if ( a.size != b.size )
		return false;
	for ( i = 0; i < a.size; i++ )
	{
		if ( a[ i ] != b[ i ] )
			return false;
	}
	return true;
}

ct_in_array( a, v )
{
	return ct_index_of( a, v ) >= 0;
}

ct_index_of( a, v )
{
	for ( i = 0; i < a.size; i++ )
	{
		if ( a[ i ] == v )
			return i;
	}
	return -1;
}

ct_is_true( v )
{
	return isdefined( v ) && v;
}

// Sends our own private notify after a delay, unless stop_msg arrives first.
ct_timeout_notify( my_msg, stop_msg, seconds )
{
	self endon( stop_msg );
	self endon( "death" );
	wait seconds;
	self notify( my_msg );
}

// Returns when self gets notify a or b, without ending the caller's thread.
ct_waittill_either( a, b )
{
	ent = SpawnStruct();
	self thread ct_relay( a, ent );
	self thread ct_relay( b, ent );
	ent waittill( "ct_returned" );
	ent notify( "ct_die" );
}

ct_relay( msg, ent )
{
	self endon( "death" );
	ent endon( "ct_die" );
	self waittill( msg );
	ent notify( "ct_returned" );
}
