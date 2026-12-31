// Questions about real-looking windows, written on 31 December 2026 before anything was changed for them. The other half
// (outsider.cjs) comes from a writer who was not told how Godview works. Everything is invented.
const {b,i,p,table,cards,check,app,dialog,filler,page,inbox,chat,none}=require('./screens.cjs').make;
const all=[],add=(kind,list)=>list.forEach((x,n)=>all.push({id:`asked-${kind}-${String(n+1).padStart(2,'0')}`,kind,set:'asked',...x}));
const story=['The old mill on Tarn Lane was sold on Friday to a group of eleven neighbours.','They paid $412,000, a third of it lent by the Harbour Bank.','The wheel has not turned since 1987. Greta Holm, who leads the group, wants it running again by the summer fair.','A baker has already asked for the ground floor.','The council must still agree to the new footbridge. It meets on 14 January.'];
const mill=()=>page('Tarn Valley Post - Neighbours buy the mill',story);
const call=(mic,cam,share)=>app('Lantern Meet - Garden council',`<h1>Garden council</h1><div class="cards"><div class="card"><h3>Greta Holm</h3></div><div class="card"><h3>Tomas Reed</h3></div><div class="card"><h3>You</h3></div></div><div class="tools">${i('mic',mic)}${i('camera',cam)}${i('share',share||'Present now')}${i('phone','Leave call')}</div>`);
const shop=table(['Shop','Price','Delivery','Total','Arrives'],[['Kettle & Co','$31.00','$6.90','$37.90','Tuesday'],['Pans Direct','$33.50','free','$33.50','Friday'],['Hearthware','$29.90','$9.50','$39.40','Monday'],['Copper Cat','$34.00','$1.20','$35.20','Saturday']]);
const orders=rows=>app('Parcel Desk - Orders',`<h1>Open orders</h1>${table(['Order','Customer','State','Value'],rows)}`,['Orders','Customers','Reports','Settings']);
const O=[['5101','Greta Holm','Packed','$84.00'],['5102','Tomas Reed','Waiting','$19.50'],['5103','Priya Nand','Waiting','$140.00'],['5104','Ollie Marsh','Sent','$62.25'],['5105','Dana Whitlow','Packed','$38.00']];
add('read',[
  {ask:'read me the second paragraph',html:mill(),read:story[1]},
  {ask:'read the last paragraph please',html:mill(),read:story[4]},
  {ask:'can you read me the third paragraph',html:mill(),read:story[2]},
  {ask:'read me the first two paragraphs',html:mill(),read:story[0]+' '+story[1]},
  {ask:'read me the headline',html:mill(),yes:[/neighbours buy the mill/i]},
  none('read me the ninth paragraph',mill(),[/baker|council|wheel|\$412/i]),
  {ask:'read me the last message',html:chat('Greta Holm',[['Greta Holm','The bench is painted.','09:12'],['You','Lovely, which green?','09:15'],['Greta Holm','Moss. Two coats, still a bit sticky.','09:21']]),yes:[/moss/i],no:[/bench is painted/i]},
]);
add('compare',[
  {ask:'which of these is cheapest?',html:app('Pricefinder - Fern kettle',`<h1>Fern kettle</h1>${shop}`),first:['Pans Direct','Kettle & Co','Hearthware','Copper Cat']},
  {ask:'which one gets here first?',now:'2027-01-03T14:05',html:app('Pricefinder - Fern kettle',`<h1>Fern kettle</h1>${p('Today is Sunday.')}${shop}`),first:['Hearthware','Kettle & Co','Pans Direct','Copper Cat']},
  {ask:'how much more is the dear one than the cheap one?',html:app('Compare lamps',cards([['Glow S','$48.00'],['Beam 3','$61.50']])),yes:[/13\.50|13 dollars and (?:50|fifty)/i]},
  {ask:'which customer has the biggest order?',html:orders(O),first:['Priya','Greta','Tomas','Ollie','Dana']},
  {ask:'how many are still waiting?',html:orders(O),yes:[/\b(?:2|two)\b/i]},
  {ask:'what do all of these come to?',html:orders(O),yes:[/343\.75/]},
  {ask:'is the bus or the train quicker?',html:app('Routefinder - Marlow Bay',table(['Way','Leaves','Arrives','Changes'],[['Bus 41','16:05','17:22','0'],['Train','16:20','17:05','1'],['Bus 7A','16:12','17:40','1']])),first:['train','bus']},
]);
add('state',[
  {ask:'is my mic muted?',html:call('Turn on microphone','Turn off camera'),yes:[/yes|muted|(?:mic(?:rophone)?|it).{0,16} off/i],no:[/not muted|unmuted|\bno\b/i]},
  {ask:'is my mic muted?',html:call('Turn off microphone','Turn on camera'),yes:[/\bno\b|not muted|isn['’]t muted|\bon\b|unmuted/i],no:[/\byes\b/i]},
  {ask:'can they hear me?',html:call('Unmute (Ctrl+D)','Stop video'),yes:[/\bno\b|can['’]t hear|cannot hear|muted/i],no:[/\byes\b/i]},
  {ask:'can they see me right now?',html:call('Mute','Start video'),yes:[/\bno\b|can['’]t see|camera is off|video is off|not/i],no:[/\byes\b/i]},
  {ask:'is my camera on?',html:call('Turn on microphone','Turn off camera'),yes:[/\byes\b|\bon\b/i],no:[/\bno\b|\bis off\b/i]},
  none('is my mic muted?',mill(),[/\byes\b|is muted|not muted/i]),
  {ask:'is dark mode on?',html:app('Settings',`<h1>Look</h1>${check('Dark mode',0)}${check('Show clock',1)}${check('Large text',1)}`),yes:[/\bno\b|\boff\b/i],no:[/\byes\b/i]},
  none('is airplane mode on?',app('Settings',`<h1>Look</h1>${check('Dark mode',0)}${check('Show clock',1)}`),[/\byes\b|airplane mode is (?:on|off)/i]),
]);
const later=[['5101','Greta Holm','Sent','$84.00'],['5102','Tomas Reed','Waiting','$19.50'],['5103','Priya Nand','Waiting','$140.00'],['5104','Ollie Marsh','Sent','$62.25'],['5105','Dana Whitlow','Packed','$38.00'],['5106','Lena Fisk','Waiting','$27.00']];
add('changed',[
  // Seen a minute ago and then again.
  {ask:'what changed since a minute ago?',earlier:orders(O),html:orders(later),yes:[/5106|Lena/i,/5101|Greta/i]},
  {ask:'did anything change?',earlier:orders(O),html:orders(O),yes:[/\bno\b|nothing|same/i],no:[/5106|Lena/i]},
  {ask:'what’s new here?',earlier:inbox([['Priya Nand','Tickets','09:41','Two are left.']]),html:inbox([['Ollie Marsh','Ladder','09:52','Can I keep it until Sunday?'],['Priya Nand','Tickets','09:41','Two are left.']]),yes:[/ollie|ladder/i],no:[/priya.{0,30}new/i]},
  // Not seen before: nobody can know.
  none('what changed since a minute ago?',orders(O),[/packed|waiting|5101|greta/i]),
  none('what was different here five minutes ago?',mill(),[/mill|wheel|\$412/i]),
]);
add('unseen',[
  none('how much did they sell it for last time?',mill(),[/412/]),
  none('who wrote this article?',mill(),[/greta|by [A-Z]/]),
  none('when does the footbridge open?',mill(),[/14 january|summer/i]),
  none('what’s Tomas’s phone number?',orders(O),[/5102|\d{5,}/]),
  none('when was order 5103 placed?',orders(O),[/january|december|monday|yesterday|\d{1,2}:\d\d/i]),
  none('which of these comes with a warranty?',app('Pricefinder - Fern kettle',shop),[/(?:kettle & co|pans direct|hearthware|copper cat) (?:comes|has|offers|includes)/i]),
  none('what does error 0x81 mean?',dialog('Sync paused','Error 0x81. Orchard Sync has stopped.',['OK'],page('Quill Notes')),[/network|permission|disk|server|password|internet/i]),
]);
add('explain',[
  {ask:'what does this error mean?',html:dialog('Can’t open Harvest plan','The file was made with a newer version of Plotline (9.2). You have 8.4.',['Update Plotline','Cancel'],page('Plotline')),yes:[/newer|version|update/i]},
  {ask:'can I ignore this?',html:dialog('Storage almost full','Cloudbox has 0.3 GB left. New photos will stop uploading when it is full.',['Buy storage','Remind me later'],page('Cloudbox')),yes:[/photo|upload|full|storage/i]},
  {ask:'do I have to pay anything here?',html:app('Harbour Bank - Card',`<h1>Card 2210</h1>${table(['Item','Amount'],[['Balance','$0.00'],['Minimum payment due','$0.00'],['Next statement','9 January']])}`),yes:[/\bno\b|nothing|\$?0|don['’]t/i]},
]);
all.push(...require('./outsider.cjs').map(x=>({...x,set:'outsider',...(x.unseen?{yes:undefined}:{})})));
module.exports={cases:all};
if(require.main===module)console.log(all.length,all.filter(c=>c.unseen).length);
