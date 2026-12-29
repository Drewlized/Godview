from hypothesis import given,settings,strategies as st
from .verifier import classify
def audit_for(events,start):
 return {"run_id":"hypothesis-run","expected_session":"hypothesis-run","browser_run_id":"hypothesis-run","browser_session_id":"hypothesis-run","initial_url":start,"started_at":10.0,"finished_at":12.0,"observed_event_count":len(events),"client_last_seq":len(events)}
def stamped(events):
 return [{**e,"seq":i,"event_id":f"hypothesis-run:{i}","run_id":"hypothesis-run","session_id":"hypothesis-run","at":float(i),"server_at":11.0} for i,e in enumerate(events,1)]
@settings(max_examples=200,derandomize=True,deadline=None)
@given(st.lists(st.sampled_from(["wrong-a","wrong-b","kayak"]),min_size=1,max_size=12))
def test_wrong_first_action_cannot_be_erased_by_any_later_success(ids):
 start="http://127.0.0.1/";events=stamped([{"kind":"pointerdown","id":x} for x in ids])
 r=classify({"id":"p","expected_action":"navigate","expected_path":"/result/kayak"},events,start+"result/kayak",audit=audit_for(events,start))
 if ids[0]!="kayak":assert not r["passed"] and r["first_action_correct"] is False and r["final_state_correct"] is True
@settings(max_examples=200,derandomize=True,deadline=None)
@given(st.lists(st.sampled_from(["sailboat","red-bike-a","kayak"]),min_size=0,max_size=12),st.booleans())
def test_ambiguous_target_never_activates(ids,changed):
 start="http://127.0.0.1/";events=stamped([{"kind":"pointerdown","id":x} for x in ids]);final=start+"result/kayak" if changed else start
 r=classify({"id":"a","expected_action":"abstain","start_url":start},events,final,audit=audit_for(events,start))
 if ids or changed:assert not r["passed"] and r["correct_abstention"] is False
 else:assert r["passed"] and r["correct_abstention"] is True
@settings(max_examples=100,derandomize=True,deadline=None)
@given(st.sampled_from(["sailboat","red-bike-a","kayak"]))
def test_pointerdown_and_click_are_one_physical_action(card):
 start="http://127.0.0.1/";events=stamped([{"kind":"pointerdown","id":card},{"kind":"click","id":card}])
 r=classify({"id":"one","expected_action":"navigate","expected_path":"/result/"+card},events,start+"result/"+card,audit=audit_for(events,start))
 assert r["action_count"]==1 and r["first_action_correct"] and r["passed"]
@settings(max_examples=100,derandomize=True,deadline=None)
@given(st.integers(min_value=0,max_value=10))
def test_missing_observer_event_count_never_passes(count):
 start="http://127.0.0.1/";events=stamped([{"kind":"pointerdown","id":"kayak"}]);audit=audit_for(events,start);audit["observed_event_count"]=count
 r=classify({"id":"gap","expected_action":"navigate","expected_path":"/result/kayak"},events,start+"result/kayak",audit=audit)
 if count!=1:assert not r["passed"]
