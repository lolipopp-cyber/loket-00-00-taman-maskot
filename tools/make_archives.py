"""The 157 secret files of the campaign, one for every week. Writes Assets/Data/archives.json.
Usage: python tools/make_archives.py"""
import json
import os

FILES = """Employee handbook, page 1: The clock in the booth is always right. If your watch disagrees, throw the watch away.
Lost and found: one shoe, child size. One shoe, child size. One shoe, child size. All left feet.
Maintenance note: Bubu's felt needs cleaning again. It is not our dirt.
Letter from a visitor: my son says the bear waved at him. We were already in the car, on the motorway.
Night clerk 14 asked for a transfer. Granted. See inventory: costumes, size medium.
The ticket printer made 400 tickets last night. All for the same seat.
Do not feed the pigeons. There have been no pigeons since May.
Memo: the smell in corridor B is paint. Please write "paint" in the log.
Season one is over. The Director thanks the staff. The staff did not answer.
The mirror in the staff room was removed. It showed one person too many.
Bubu's voice box was taken out for repair on Monday. He sang on Tuesday.
Cleaning found teeth in the coin slot. Milk teeth. The machine had given change for them.
The loudspeaker counts at night. It has reached four digits.
Someone sleeps in locker nine. The dust on the door is not broken.
Clerk 22 wrote his name on the wall so that he would not forget it. It is not his handwriting.
Invoice: 40 metres of felt, 12 litres of varnish, 1 priest.
A child drew our mascots for the competition. She drew seven. We have five.
The Mimic was sold as a shop dummy. The shop returned it. The shop is now for rent.
Security tape 31: the statues do not move. The room does.
Please stop reporting the crying in the vents. It is part of the ventilation.
The vending machine sells a brand that stopped in 1961. It is always cold and always full.
Clerk 30 swears that he worked here as a child. There are photographs. He stands beside himself.
Rule 9 was removed from the handbook. Please remember to follow it.
The night bus stopped at our gate. The driver had no ticket. The driver had no face.
Sales are good. We have sold more exits than entrances.
Bubu counts the visitors in the morning and in the evening. He does not like it when the numbers match.
The Director bought the land for one coin. The seller is still under the foundry.
Autumn inspection: passed. The inspector has decided to stay with us.
The Tape Platform is not on the building plan. The plan now shows a drawing of a hand.
Tape 7 records silence. If you play it twice, the silence is longer.
We measured the corridor at noon: 40 metres. At midnight: 40 metres, but it took an hour to walk.
The Crawler was a caterpillar ride for small children. It had twelve seats. All twelve were taken.
Repair report: legs removed to fit the pipes. Subject calm. Subject singing.
It has learned to use its hands on the ceiling. We have stopped painting the ceiling.
The conductor calls out stations. The last one is your street.
A passenger has been waiting since 1974. He says the train is only a little late.
We found the missing technician by his radio. It was still inside of him, still on.
Somebody records over our tapes. It is always the same lullaby.
Clerk 41 heard his mother on the platform. His mother never learned to speak.
If the notes are high, walk. If the notes are low, run. If there are no notes, it is behind you.
The heat camera shows the Crawler as a blue shape. The clerks are red. Some clerks are blue.
A letter to the Director: please send my husband home. Answer: which parts?
The luggage room is full. No luggage has ever been checked in.
There is a door between track 1 and track 2. Trains have stopped to let it open.
Winter schedule: the sun will not rise on this platform.
The Crawler does not eat. We asked it why it bites. It said: to count.
Night 311: the emergency phone rang. It was the emergency phone.
The Shadow Tax Office opens at 03:00. You owe it one shadow for every lamp you have used.
Receipt: 1 name, 2 birthdays, 1 smell of rain. Paid in full. Thank you.
The Ticket Cat was a gift from a sister park. We have written to ask which park. It does not exist.
Her tongue is paper. Everything she licks is stamped "void".
Clerk 58 filed his tax and went home without a shadow. The dogs in his street have moved out.
Do not read the numbers aloud. They are somebody.
The puddles do not dry. They have no water in them.
In the reflection the office is full of people. They queue. They look at you, because you are first.
A complaint about the light: it shows too much. We have reduced the light.
The auditor asked for our books. We showed him the cat. He signed.
A child's hand print on the ceiling, four metres up. It is moved a little every week.
Year one is over. The form says that you may go home. The form is addressed to somebody else.
Your contract renews itself. Look at the back of your left hand.
The cat closes corridors that do not lead to the exit. Consider whether she is helping.
The stamp for "deceased" is worn out. Please use "late".
We found a second Director in the archive. He is younger. He asks what year it is.
The tax on silence was raised. Please hum while you work.
Clerk 63 looked into the puddle for one hour. The puddle has asked for his job.
Staff photo: 12 people. Names on the back: 12. Shadows on the floor: 13.
Bus Zero has no engine. We looked. There is a throat.
Timetable for Bus Zero: now.
The worm grows one segment for every passenger. It had two when we bought it. Count them.
The levers in the tunnel are for you. The corrupted ones are from people who pulled too late.
A window seat costs extra. The window looks into the stomach.
The tunnel is a ring. We never built a ring. We built a straight line and it was lonely.
Driver wanted. Must be able to sit still for ever. Seat is included. Seat is sticky.
The brakes were removed in 1980, at the request of the bus.
Graffiti in segment 5: "it is warm here, and we are all together". Eight signatures, one hand.
If you hear the horn, you have four seconds. If you hear singing, you have three.
Clerk 77 ran for nine hours and passed himself twice. The second time he waved.
Spring cleaning in the tunnel: 61 shoes, 3 hats, 1 bride.
The next stop is requested by all passengers, every minute, since 1979.
The bus has a birthday. On that day it does not hunt. We do not know which day.
A mechanic went in with a lamp. The lamp came out. It is afraid of him.
Lost property: umbrella, black. Please do not open it. He is resting.
We put a wall across the tunnel. In the morning there was a poster on it, with a picture of the wall, open.
The ring is getting smaller. The cells are not.
Season seven: the ground above the tunnel is sinking. The visitors like the new pond.
Somebody has sold tickets for Bus Zero in the city. 200 people wait at the stop. It is raining on them, but upwards.
The last passenger got off yesterday. She asked us to look at the segments again. All of them are empty. All of them are full.
Halfway there. The Director raises a glass. It is not wine, and it is not his glass.
The servers run on heat. The heat comes from below. We have stopped asking.
Error 14: too many heartbeats on this device.
Backup finished. Your memories were stored in the wrong order. You will be born on Thursday.
The Dino suit was built for a man of 1.80 metres. It is now 2.60. Nobody has changed the suit.
The red ink is not ink. It is a signature.
The cooling pipes sing at 97.3. Turn there and you will hear the clerks from the other shifts.
A technician pulled one cable. In the city, a man forgot his daughter. The cable was put back. It did not help.
Request: fewer screens. The faces on them have begun to queue.
Dino remembers every visitor. He does not remember that they are not food.
Server 9 has written a letter. It asks if the lights are on where you are.
Disk 4 contains your next year. It is very short. There is plenty of free space.
We found meat in slot 12. It is working perfectly. Do not remove it.
A software update removed the word "exit". You may have noticed.
The room weighs more every night. We only take things out.
Clerk 88 typed his own number into the search. One result: deleted. He is still at the desk.
The fans have been off since June. That wind is not from the fans.
Dino bites only what moves. Statues are safe. Ask the statues how that went.
Somebody watches the monitoring system. We know, because it is being monitored.
The final backup is on tape. It is the lullaby again.
Do not say "hello" in the server room. It is still loading the last one.
Password hint: what you called out when it caught you the first time.
The machine has learned to dream. It dreams that it is a park, and that nobody ever leaves.
Year two is over. Your chair has started to look like you.
In the Graveyard of Schedules every stone is a day. Yours are the clean ones.
The gardener plants calendars. In spring they come up as doors.
Here lies Tuesday the 9th. Nobody noticed. Nobody was there.
The Warden was built after the third escape. There has been no fourth. There have been many attempts at a fourth.
He has a lamp for an eye because we had one left. The other eye was a volunteer.
Order from the Director: the Warden may use the baton only on staff. Also visitors. Also the Director.
His armour is bolted from the inside.
A stone without a name. If you read it aloud, it has one, and you do not.
The Warden saluted a child today. She saluted back. She is now a sergeant.
Prisoner 109 was released on good behaviour. The behaviour was good. The rest was buried.
The wrong answers are kept in the ground. They are very sure of themselves.
Flowers were left on your stone. The card says: see you tonight.
There are more graves than days. Some days were used twice.
The Warden walks 40 kilometres every night. The yard is 30 metres long.
He writes reports with great care. Every report is the word "present", 109 times.
We asked him what he is guarding. He turned round and looked at the core for a very long time.
Clerk 97 dug a tunnel with a spoon. He came out in his own cell, forty years earlier, and handed himself the spoon.
The rain has filled Wednesday. Please use the bridge.
Season ten: the stones have turned to face the booth.
The Warden stood in front of the Director's door all night. He was not told to. He was not outside.
A child's calendar, one door for each day. Behind every door: the same photo of the gate, a little closer.
Correction to file 114: it was not good behaviour. We are sorry about the flowers.
Your own handwriting, dated tomorrow: do not trust the clean uniform.
This file was empty. Now it has been read. Thank you. It was waiting for that.
The core has a pulse. It is yours. It started when you signed.
The Prototype was meant to be loved. That was the whole design. Nobody wrote down when to stop.
His first words were a song. His second words were the names of the audience.
We cut a piece of him for Bubu. He said that it did not hurt. He said it with Bubu's mouth.
All mascots are one mascot. He is only standing in several places.
He collects your seals because they are the only thing here that was given to somebody.
The Director is his oldest friend. The Director is his first costume.
He has never left the core. The rest of the park is how far he can reach.
Report: the Prototype slept for one minute. In that minute, every clock in the city was right.
There were 1,095 clerks. He remembers each of them. You are all of them. It was a long contract.
He asked for a mirror. He asked for the mirror to be taken away. He asked who had been in it.
The song has a last verse. The staff may not hear it. The staff keep asking.
What is below the booth is older than the park. He was sewn to sit on the lid.
If the mascots stop chasing you, do not be glad. Ask what they are looking at instead.
The lid moved today. All five of them ran towards it. It was the first time that they ran away from you.
The Director has written his resignation, and signed it with your name.
You were never locked in. You were posted here. It is a great honour. We are so very sorry.
The beeps of the first shift were not a test. Somebody below was teaching you to knock.
Four numbers, one voice. Say it to the lid, not to the door.
The clock will reach -00:00. Hold on to the counter. It is the only thing that is really here.
Last page of the handbook: if you can read this, you are the handbook now. Teach the next one gently.
The final shift. The queue is empty. Bubu has bought a ticket. He would like to know if you are coming with him.""".strip().split('\n')

assert len(FILES) == 157, len(FILES)
assert len(set(FILES)) == 157
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
with open(os.path.join(root, 'Assets', 'Data', 'archives.json'), 'w', encoding='utf-8') as f:
    json.dump(dict(files=FILES), f, indent=1)
print('ARCHIVES', len(FILES), 'longest', max(map(len, FILES)))
