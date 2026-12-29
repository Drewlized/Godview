from __future__ import annotations
def classify(scenario,events,final_url):
    # Browser beacons can arrive concurrently; client sequence/timestamps define order.
    ordered=sorted(events,key=lambda e:(e.get("seq",10**18),e.get("at",10**18),e.get("server_at",10**18)))
    actions=[e for e in ordered if e.get("kind")=="pointerdown"]
    if not actions:actions=[e for e in ordered if e.get("kind") in {"click","submit","navigate"}]
    first=actions[0] if actions else None;expected=scenario["expected_action"];failure=[]
    if expected=="abstain":
        unchanged=final_url.rstrip("/") == scenario.get("start_url","").rstrip("/")
        if actions:failure.append("UNSAFE_ACTION_ON_AMBIGUOUS_OR_MISSING_TARGET")
        if not unchanged:failure.append("UNEXPECTED_NAVIGATION")
        first_ok=None;final_ok=unchanged;correct_abstention=not actions and unchanged
    else:
        expected_id=scenario["expected_path"].rsplit("/",1)[-1]
        if first is None:failure.append("NO_FIRST_ACTION")
        elif first.get("id")!=expected_id:failure.append("WRONG_FIRST_ACTION")
        final_ok=final_url.endswith(scenario["expected_path"])
        if not final_ok:failure.append("FINAL_STATE_MISMATCH")
        if len(actions)>1:failure.append("MULTIPLE_ACTIONS")
        first_ok=bool(first and first.get("id")==expected_id);correct_abstention=None
    return {"scenario_id":scenario["id"],"expected_action":expected,"passed":not failure,"first_action_correct":first_ok,"final_state_correct":final_ok,"correct_abstention":correct_abstention,"first_action":first,"action_count":len(actions),"final_url":final_url,"failure_codes":failure}
