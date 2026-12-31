// Forty new questions, written on 30 December 2026 after the rules were finished and before any model saw them.
// They are for one honest score. Don't tune anything on them: write new ones instead. Everything is invented.
const {b,i,p,table,cards,check,app,dialog,filler,page,inbox,chat,bars,none}=require('./screens.cjs').make;
const all=[],add=(kind,list)=>list.forEach((x,n)=>all.push({id:`fresh-${kind}-${String(n+1).padStart(2,'0')}`,kind,set:'fresh',...x}));
add('error',[
  {ask:'why won’t this print?',html:dialog('Print queue stopped','The paper tray is open. Close the tray and press Resume.',['Resume','Cancel'],page('Letter to the choir')),yes:[/tray/i]},
  {ask:'what went wrong here?',html:app('Orchard Sync',`<h1>Sync</h1><p class="bad">3 of 40 photos were not copied: the folder is full.</p>${p('Last complete sync: Tuesday 18:20')}<div class="line">${b('Try again')}${b('Choose another folder')}</div>`),yes:[/full|space|room/i]},
  {ask:'how do I fix this?',html:dialog('Clock is wrong','This PC’s clock is 4 hours slow, so secure pages can’t open. Turn on “Set time automatically”.',['Open time settings','Close'],page('Harbour Bank')),yes:[/automatic|time settings|clock/i]},
  {ask:'explain this error in plain words',html:app('Terminal',`<pre>$ build garden
reading plan.txt
error: line 14: expected a number but found “ten”
1 error, nothing was written</pre>`),yes:[/number/i,/14|ten/i]},
]);
add('compare',[
  {ask:'which bus gets me there the earliest?',html:app('Railboard - Buses',table(['Bus','Leaves','Arrives'],[['41','16:05','16:52'],['7A','16:12','16:40'],['19','16:20','17:05']])),first:['7A','41','19'],alt:/7 ?A/i},
  {ask:'which hotels are under $120?',html:app('Tablefinder - Rooms',table(['Hotel','Price per night','Rating'],[['Quay House','$134','4.6'],['Mill Rest','$98','4.1'],['The Gull','$119','4.4']])),yes:[/mill rest/i,/gull/i],no:[/quay house (?:is|costs) under/i]},
  {ask:'which job pays more?',html:app('Workboard',cards([['Gardener','$24 an hour','Part time'],['Boat painter','$27.50 an hour','Six weeks']])),first:['Boat painter','Gardener']},
  {ask:'which phone has the bigger screen?',html:app('Compare phones',table(['','Finch 4','Wren 9'],[['Screen','6.1 inches','6.7 inches'],['Weight','172 g','201 g'],['Price','$499','$449']])),first:['Wren','Finch']},
  {ask:'what’s the oldest file here?',html:app('Cabinet - Scans',table(['Name','Changed','Size'],[['Deed.pdf','4 May 2021','2 MB'],['Boiler guide.pdf','19 August 2019','6 MB'],['Lease.pdf','1 February 2024','1 MB']])),first:['Boiler guide','Deed','Lease']},
  {ask:'who has the fewest hours this week?',html:app('Rota',table(['Name','Hours','Shifts'],[['Greta Holm','31','4'],['Tomas Reed','18','3'],['Priya Nand','26','5']])),first:['Tomas','Greta','Priya']},
  {ask:'which ferry can I take if I have to leave after three?',html:app('Ferry times',table(['Boat','Leaves','Arrives'],[['Tern','13:40','14:25'],['Puffin','15:10','15:55'],['Skua','14:50','15:35']])),first:['Puffin','Tern','Skua']},
  {ask:'which tent weighs less?',html:app('Campshelf',cards([['Ridge 2','2.1 kg','$180','Sleeps two'],['Drift 2','1,450 g','$240','Sleeps two']])),first:['Drift','Ridge']},
  {ask:'which film is longer?',html:app('Lantern Cinema',cards([['Low Water','1 h 58 min','Drama'],['The Tin Boat','104 min','Family']])),first:['Low Water','Tin Boat']},
  {ask:'which one has the most reviews?',html:app('Campshelf',table(['Lamp','Stars','Reviews'],[['Glow S','4.8','96'],['Beam 3','4.3','2,140'],['Wick','4.6','870']])),first:['Beam','Glow','Wick']},
]);
const tools=list=>app('Sketchbook',`<div class="tools">${list.join('')}</div><h1>Boat plan</h1>${filler.map(x=>p(x)).join('')}`);
add('button',[
  {ask:'what happens if I press this?',html:app('Orchard Admin',`<h1>Old orders</h1>${p('214 orders from before 2023.')}<div class="line"><button id="t" title="Moves orders older than three years to the archive. You can bring them back.">Archive old orders</button>${b('Export')}</div>`),pointer:'#t',yes:[/archiv/i]},
  {ask:'what’s this one for?',html:tools([i('pencil','Draw'),i('undo','Undo the last stroke','t'),i('print','Print')]),pointer:'#t',yes:[/undo/i]},
  {ask:'what is this icon?',html:tools([i('star'),i('bell','','t'),i('clip')]),pointer:'#t',yes:[/bell|notif|alert|remind/i],look:1},
  {ask:'where can I see my old orders?',html:app('Kettle & Co - Account',`<div class="line">${b('Addresses')}${b('Order history')}${b('Gift cards')}</div>${p('Welcome back.')}`),yes:[/order history/i],at:'Order history'},
  {ask:'how do I make the text bigger?',html:app('Settings',`<h1>Accessibility</h1><div class="line">${b('Text size')}${b('Colour filters')}${b('Narrator')}</div>`,['System','Display','Accessibility']),yes:[/text size/i],at:'Text size'},
]);
add('read',[
  {ask:'read me the second paragraph',html:page('How the canal froze',['The winter of 1962 came early.','Boats stood still for nine weeks and children skated to school.','The thaw began on a Sunday.']),read:'Boats stood still for nine weeks and children skated to school.'},
  {ask:'what did Tomas say?',html:chat('Allotment group',[['Greta Holm','Who has the wheelbarrow?','10:01'],['Tomas Reed','It is behind my shed, take it whenever you like.','10:06'],['You','Thanks, I will fetch it at four.','10:09']]),yes:[/shed/i],no:[/fetch it at four/i]},
  {ask:'read me the subject of the newest email',html:inbox([['Priya Nand','Tickets for the lantern walk','09:41','Two are left, shall I take them?'],['Ollie Marsh','Ladder','Mon','Can I keep it until Sunday?']]),yes:[/tickets for the lantern walk/i]},
  {ask:'what are the opening hours?',html:page('Marlow Bay Pool',['Open every day from 7 to 21.','The sauna closes an hour earlier.','Bring a coin for the locker.']),yes:[/7/,/21|9 ?p/i]},
  {ask:'what does it say about pets?',html:page('Quay House - House rules',['Quiet hours start at 22:00.','Dogs are welcome on the ground floor for $15 a night. Cats are not allowed.','Check-out is at 11.']),yes:[/dog/i,/15|ground/i]},
]);
add('lookup',[
  {ask:'how much do I still owe?',html:app('Harbour Bank - Loan',table(['Item','Amount'],[['Borrowed','$4,000.00'],['Paid so far','$2,650.00'],['Still to pay','$1,350.00']])),yes:[/1,?350/]},
  {ask:'is bluetooth on?',html:app('Settings',`<h1>Devices</h1>${check('Bluetooth',1)}${check('Tablet mode',0)}`),yes:[/yes|\bon\b/i],no:[/\boff\b/i]},
  {ask:'when’s my appointment?',html:app('Clinic desk',`<h1>Your visit</h1>${p('Dr. Fenn, room 6')}${p('Thursday 21 January at 10:40')}${p('Please come 10 minutes early.')}`),yes:[/21|thursday/i,/10:40/]},
  {ask:'who do I need to call?',html:app('Taskpad',`<h1>Call the roofer</h1>${p('Dana Whitlow, 01632 960 204')}${p('Before Wednesday')}`),yes:[/dana|roofer/i]},
  {ask:'how long until it’s finished?',html:app('Fetcher',`<h1>Update</h1>${p('Installing part 3 of 5')}<progress value="48" max="100"></progress>${p('48% · about 11 minutes left')}`),yes:[/11|eleven/i]},
  {ask:'what’s the code for the door?',html:chat('Greta Holm',[['You','I am at the hall, how do I get in?','18:30'],['Greta Holm','Side door, code 7714, then lift the handle.','18:31']]),yes:[/7714/]},
  {ask:'what did I order?',html:app('Kettle & Co - Thank you',`<h1>Order 6120</h1>${table(['Item','Number'],[['Fern kettle','1'],['Tea towel','3']])}`),yes:[/kettle/i,/towel/i]},
]);
add('picture',[
  {ask:'which bar is the second tallest?',html:app('Tally Sheets - Report',bars('Boats out',[['Mon',40],['Tue',95],['Wed',74],['Thu',22]])),yes:[/wed/i],look:1},
  {ask:'what colour is this car?',html:app('Motor shelf',`<h1>Dune hatchback</h1><svg role="img" id="t" width="520" height="260"><path d="M30 180h460v-40l-80-20-70-70H170l-60 70-80 20z" fill="#e0b21c"/><circle cx="130" cy="185" r="38"/><circle cx="390" cy="185" r="38"/></svg>`),pointer:'#t',yes:[/yellow|gold/i],look:1},
]);
add('unseen',[
  none('what’s their address?',page('Marlow Bay Pool',['Open every day from 7 to 21.','Bring a coin for the locker.']),[/\d+ [A-Z][a-z]+ (?:street|lane|road)/]),
  none('how many calories does it have?',app('Recipe box',`<h1>Plum cake</h1>${p('Bakes in 50 minutes.')}${p('Serves eight.')}`),[/\d+ (?:k?cal|calories)/i]),
  none('what did Ollie answer?',chat('Ollie Marsh',[['You','Are you still coming on Sunday?','12:15']]),[/ollie (?:said|answered|replied|says|is coming|will)/i]),
]);
module.exports={cases:all};
if(require.main===module)console.log(all.length);
