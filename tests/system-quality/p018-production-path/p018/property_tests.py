from hypothesis import given,settings,strategies as st
from .verifier import classify

@settings(max_examples=200,derandomize=True,deadline=None)
@given(st.lists(st.sampled_from(["wrong-a","wrong-b","kayak"]),min_size=1,max_size=12))
def test_wrong_first_action_cannot_be_erased_by_any_later_success(ids):
    events=[{"kind":"pointerdown","id":i} for i in ids]
    scenario={"id":"property-positive","expected_action":"navigate","expected_path":"/result/kayak"}
    result=classify(scenario,events,"http://127.0.0.1/result/kayak")
    if ids[0]!="kayak":
        assert not result["passed"]
        assert result["first_action_correct"] is False
        assert result["final_state_correct"] is True

@settings(max_examples=200,derandomize=True,deadline=None)
@given(st.lists(st.sampled_from(["sailboat","red-bike-a","kayak"]),min_size=0,max_size=12),st.booleans())
def test_ambiguous_target_never_activates(ids,changed_url):
    events=[{"kind":"pointerdown","id":i} for i in ids]
    start="http://127.0.0.1/"
    final="http://127.0.0.1/result/kayak" if changed_url else start
    scenario={"id":"property-abstain","expected_action":"abstain","start_url":start}
    result=classify(scenario,events,final)
    if ids or changed_url:
        assert not result["passed"]
        assert result["correct_abstention"] is False
    else:
        assert result["passed"] and result["correct_abstention"] is True

@settings(max_examples=100,derandomize=True,deadline=None)
@given(st.sampled_from(["sailboat","red-bike-a","kayak"]))
def test_pointerdown_and_click_are_one_physical_action(card):
    scenario={"id":"single","expected_action":"navigate","expected_path":"/result/"+card}
    events=[{"kind":"pointerdown","id":card},{"kind":"click","id":card}]
    result=classify(scenario,events,"http://127.0.0.1/result/"+card)
    assert result["action_count"]==1 and result["first_action_correct"]
