# The fixed plan for two windows

`CrossPlan.Read` turns a request into a plan: which window to read, which values to
find there and, for a later patch, which window they go to. It uses the request's
words and nothing else. No model, window title or window text takes part, and a
finished plan cannot be changed. This patch adds the plan only. Nothing calls it yet.

| Request | Plan |
| --- | --- |
| What date is in the Outlook email? | Read a date in “the Outlook email” |
| When is the dentist appointment in my email? | Read a date, and a time if there is one |
| Copy the total from the invoice PDF into the Excel sheet | Read an amount. Destination: Excel sheet |
| Add the dentist appointment from this email to my calendar | Read a date and time. The title comes from the request |

There is no plan when the request says not to, only asks how, names no window, asks
for a second job such as sending, or has any part that was not understood. Those
requests work as they did before.

Passwords, PINs, one-time codes and card numbers are recognised and never get a
plan. Neither do bank account, routing and passport numbers. A plain “the code” counts
as secret. A postal, tracking or product code does not.

Only English requests are understood.

A flight, hotel or order “confirmation code” is a booking number, so it gets a plan. A
question about a named window that no plan covers, such as “who sent the Outlook
email”, is marked, so that the window in front isn't asked instead.

## Checks

- `dotnet run --project tests/cross-plan`: 101 checks, including test cases L4, L5
  and L6 of the design.
- `dotnet build src/DrewOrbit.csproj -c Release -p:EnableWindowsTargeting=true`
