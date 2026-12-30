# Asking before risky buttons

A test written by another reviewer found 27 of 65 labels that GODVIEW pressed without a question: 24
delete, send and buy labels in other languages, plus "Book now", "Deploy to production" and "Merge pull
request". It happened when the person named a link, list item or tab, or pointed at a button.

Now a label asks first when it:

- names a lasting effect in English or one of about 45 other languages, also inside a short phrase
- hides or disguises a letter with invisible, full-width or mixed-alphabet characters
- is a single short word in another writing system on a button, menu item or link, because its effect is unknown

Ordinary titles such as "Norway", "Book review" and "Café menu" are still pressed at once.

| Check | Before | After |
|---|---|---|
| `tests/skydive-behaviors`, risky labels let through | 27 | 0 |
| `tests/Grounding.ps1`, eight risky and three plain items in a real list window | not run | 11 of 11 right |
| `tests/Grounding.ps1`, 100 targeting trials | 96 right | 96 right |

## Limits

- Text without accents in a language outside the list can still look like a title.
- The word lists were not checked by native speakers.
- An icon without a name still depends on the picture question, not on this rule.
