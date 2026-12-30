# P1-01 · Multilingual app requests

At [0a32f08](https://github.com/Drewlized/Godview/commit/0a32f08e7b182879603349319c0fd2b882918d04), complete spoken app requests can resolve localized names to existing Windows app routes. Examples include “¿puedes abrir la calculadora?”, “Abre el bloc de notas” and “Could you abrir la calculadora?”. Installed app aliases are resolved through the existing local app list.

The normalizer preserves unknown destinations, negated requests, discussion and compound instructions. Website requests retain their existing route. This change does not translate dictated text or search payloads.

The Release build passed without warnings. Sixteen checks against the production assembly passed, covering Spanish, French, German, Italian, mixed-language requests and non-action controls. These checks use text fixtures. Live transcription, accents, code switching and actual launches with installed multilingual models remain unverified.
