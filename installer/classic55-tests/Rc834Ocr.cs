using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms;
using Nikse.SubtitleEdit.Forms.Translate;
using Nikse.SubtitleEdit.Forms.Ocr;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Ocr;
using Nikse.SubtitleEdit.Logic.ClassicImageExport;
namespace Classic54Tests;
public class Rc8Ocr {
 [Fact] public void Cases(){
 Nikse.SubtitleEdit.Logic.ClassicFormats.ClassicFormatRegistry.Register();
 using var parent=new Form();var sub=new Subtitle();sub.Paragraphs.Add(new Paragraph("",0,1000));int n=0,f=0;
 var rows=@"dan	sy’g	syg
dan	123 sy’g 456	123 syg 456
deu	13Oj§hrie	130-jährige
deu	123 13Oj§hrie 456	123 130-jährige 456
deu	abbeif$en	abbeißen
deu	123 abbeif$en 456	123 abbeißen 456
deu	abreif$en	abreißen
deu	123 abreif$en 456	123 abreißen 456
deu	abschlief$en	abschließen
deu	123 abschlief$en 456	123 abschließen 456
deu	Auf$erdem	Außerdem
deu	123 Auf$erdem 456	123 Außerdem 456
deu	aufschlief$en	aufschließen
deu	123 aufschlief$en 456	123 aufschließen 456
deu	aufZ>er	außer
deu	123 aufZ>er 456	123 außer 456
deu	begrL'llZ>en	begrüßen
deu	123 begrL'llZ>en 456	123 begrüßen 456
deu	begrUf$t	begrüßt
deu	123 begrUf$t 456	123 begrüßt 456
deu	beif$t	beißt
deu	123 beif$t 456	123 beißt 456
deu	beif2>en	beißen
deu	123 beif2>en 456	123 beißen 456
deu	blof$	bloß
deu	123 blof$ 456	123 bloß 456
deu	Blol2>	Bloß
deu	123 Blol2> 456	123 Bloß 456
deu	blol3>	bloß
deu	123 blol3> 456	123 bloß 456
deu	de__n	den
deu	123 de__n 456	123 den 456
deu	drauf$en	draußen
deu	123 drauf$en 456	123 draußen 456
deu	entbl6f$en	entblößen
deu	123 entbl6f$en 456	123 entblößen 456
deu	F§hnlein	Fähnlein
deu	123 F§hnlein 456	123 Fähnlein 456
deu	FLif$e	Füße
deu	123 FLif$e 456	123 Füße 456
deu	Fuf$	Fuß
deu	123 Fuf$ 456	123 Fuß 456
deu	fUrAusweichmanc'§ver	für Ausweichmanöver
deu	123 fUrAusweichmanc'§ver 456	123 für Ausweichmanöver 456
deu	G€fUhl6	Gefühle
deu	123 G€fUhl6 456	123 Gefühle 456
deu	G€StFUpp	Gestrüpp
deu	123 G€StFUpp 456	123 Gestrüpp 456
deu	genief$en	genießen
deu	123 genief$en 456	123 genießen 456
deu	gestof$en	gestoßen
deu	123 gestof$en 456	123 gestoßen 456
deu	gief$t	gießt
deu	123 gief$t 456	123 gießt 456
deu	gr6f$te	größte
deu	123 gr6f$te 456	123 größte 456
deu	gr6f$ten	größten
deu	123 gr6f$ten 456	123 größten 456
deu	grClf$en	grüßen
deu	123 grClf$en 456	123 grüßen 456
deu	grof$	groß
deu	123 grof$ 456	123 groß 456
deu	grof$artig	großartig
deu	123 grof$artig 456	123 großartig 456
deu	grof$artigen	großartigen
deu	123 grof$artigen 456	123 großartigen 456
deu	grof$e	große
deu	123 grof$e 456	123 große 456
deu	grof$er	großer
deu	123 grof$er 456	123 großer 456
deu	grof$es	großes
deu	123 grof$es 456	123 großes 456
deu	grof3>artige	großartige
deu	123 grof3>artige 456	123 großartige 456
deu	grol2>	groß
deu	123 grol2> 456	123 groß 456
deu	grol2>en	großen
deu	123 grol2>en 456	123 großen 456
deu	grol3>es	großes
deu	123 grol3>es 456	123 großes 456
deu	gror$er	großer
deu	123 gror$er 456	123 großer 456
deu	Gruf$	Gruß
deu	123 Gruf$ 456	123 Gruß 456
deu	grUf$en	grüßen
deu	123 grUf$en 456	123 grüßen 456
deu	H€Y	Hey
deu	123 H€Y 456	123 Hey 456
deu	hc'§r	hör
deu	123 hc'§r 456	123 hör 456
deu	heif$	heiß
deu	123 heif$ 456	123 heiß 456
deu	heif$e	heiße
deu	123 heif$e 456	123 heiße 456
deu	heif$es	heißes
deu	123 heif$es 456	123 heißes 456
deu	Heif$t	Heißt
deu	123 Heif$t 456	123 Heißt 456
deu	heif3>en	heißen
deu	123 heif3>en 456	123 heißen 456
deu	heifZ>e	heiße
deu	123 heifZ>e 456	123 heiße 456
deu	heil2>en	heißen
deu	123 heil2>en 456	123 heißen 456
deu	heil2>t	heißt
deu	123 heil2>t 456	123 heißt 456
deu	heir$	heiß
deu	123 heir$ 456	123 heiß 456
deu	i'§ffne	Öffne
deu	123 i'§ffne 456	123 Öffne 456
deu	KUS1I€	Küste
deu	123 KUS1I€ 456	123 Küste 456
deu	l§uft's	läuft's
deu	123 l§uft's 456	123 läuft's 456
deu	lief2>en	ließen
deu	123 lief2>en 456	123 ließen 456
deu	Mal2>en	Maßen
deu	123 Mal2>en 456	123 Maßen 456
deu	muss_'§e	musste
deu	123 muss_'§e 456	123 musste 456
deu	nic_l_1t	nicht
deu	123 nic_l_1t 456	123 nicht 456
deu	reif$	reiß
deu	123 reif$ 456	123 reiß 456
deu	reif$en	reißen
deu	123 reif$en 456	123 reißen 456
deu	reilZ>	reiß
deu	123 reilZ> 456	123 reiß 456
deu	schc'§n	schön
deu	123 schc'§n 456	123 schön 456
deu	Scheif$e	Scheiße
deu	123 Scheif$e 456	123 Scheiße 456
deu	Scheil3>er	Scheißer
deu	123 Scheil3>er 456	123 Scheißer 456
deu	ScheilZ>	Scheiß
deu	123 ScheilZ> 456	123 Scheiß 456
deu	Scheir$oling	Scheißding
deu	123 Scheir$oling 456	123 Scheißding 456
deu	scheuf$lich	scheußlich
deu	123 scheuf$lich 456	123 scheußlich 456
deu	schief$en	schießen
deu	123 schief$en 456	123 schießen 456
deu	Schief3>en	Schießen
deu	123 Schief3>en 456	123 Schießen 456
deu	schiefZ>t	schießt
deu	123 schiefZ>t 456	123 schießt 456
deu	schlief$en	schließen
deu	123 schlief$en 456	123 schließen 456
deu	Schlief$lich	Schließlich
deu	123 Schlief$lich 456	123 Schließlich 456
deu	schlief2>lich	schließlich
deu	123 schlief2>lich 456	123 schließlich 456
deu	Schmeif$	Schmeiß
deu	123 Schmeif$ 456	123 Schmeiß 456
deu	Schmeif$t	Schmeißt
deu	123 Schmeif$t 456	123 Schmeißt 456
deu	siil$	süß
deu	123 siil$ 456	123 süß 456
deu	sLif$	süß
deu	123 sLif$ 456	123 süß 456
deu	SLif$e	Süße
deu	123 SLif$e 456	123 Süße 456
deu	SLif$er	Süßer
deu	123 SLif$er 456	123 Süßer 456
deu	sLif$es	süßes
deu	123 sLif$es 456	123 süßes 456
deu	sL'lf$e	süße
deu	123 sL'lf$e 456	123 süße 456
deu	sp§ter	später
deu	123 sp§ter 456	123 später 456
deu	Spaf$	Spaß
deu	123 Spaf$ 456	123 Spaß 456
deu	Spaf2>	Spaß
deu	123 Spaf2> 456	123 Spaß 456
deu	Spal2>	Spaß
deu	123 Spal2> 456	123 Spaß 456
deu	spief$ig	spießig
deu	123 spief$ig 456	123 spießig 456
deu	ST@HNT	STÖHNT
deu	123 ST@HNT 456	123 STÖHNT 456
deu	stof$en	stoßen
deu	123 stof$en 456	123 stoßen 456
deu	Straf$e	Straße
deu	123 Straf$e 456	123 Straße 456
deu	sUf$	süß
deu	123 sUf$ 456	123 süß 456
deu	SUf$e	Süße
deu	123 SUf$e 456	123 Süße 456
deu	Uben/vachen	Überwachen
deu	123 Uben/vachen 456	123 Überwachen 456
deu	Uben/vacher	Überwacher
deu	123 Uben/vacher 456	123 Überwacher 456
deu	Uben/vacht	Überwacht
deu	123 Uben/vacht 456	123 Überwacht 456
deu	Uben/vachungen	Überwachungen
deu	123 Uben/vachungen 456	123 Überwachungen 456
deu	Uben/vachungsgesetz	Überwachungsgesetz
deu	123 Uben/vachungsgesetz 456	123 Überwachungsgesetz 456
deu	Uben/vinden	überwinden
deu	123 Uben/vinden 456	123 überwinden 456
deu	UberAuf$erirdische	über Außerirdische
deu	123 UberAuf$erirdische 456	123 über Außerirdische 456
deu	Vorstof$	Vorstoß
deu	123 Vorstof$ 456	123 Vorstoß 456
deu	VVeif3>t	Weißt
deu	123 VVeif3>t 456	123 Weißt 456
deu	w§re	wäre
deu	123 w§re 456	123 wäre 456
deu	W§ren's	Wären's
deu	123 W§ren's 456	123 Wären's 456
deu	w§r's	wär's
deu	123 w§r's 456	123 wär's 456
deu	Weif$	Weiß
deu	123 Weif$ 456	123 Weiß 456
deu	Weif$t	Weißt
deu	123 Weif$t 456	123 Weißt 456
deu	weif2>	weiß
deu	123 weif2> 456	123 weiß 456
deu	weif3>	weiß
deu	123 weif3> 456	123 weiß 456
deu	weifZ>	weiß
deu	123 weifZ> 456	123 weiß 456
deu	WeifZ>t	Weißt
deu	123 WeifZ>t 456	123 Weißt 456
deu	weilZ>	weiß
deu	123 weilZ> 456	123 weiß 456
deu	Woherweif$t	Woher weißt
deu	123 Woherweif$t 456	123 Woher weißt 456
deu	WUl'd€	würde
deu	123 WUl'd€ 456	123 würde 456
deu	zerbeif$en	zerbeißen
deu	123 zerbeif$en 456	123 zerbeißen 456
deu	zerbeif$t	zerbeißt
deu	123 zerbeif$t 456	123 zerbeißt 456
eng	|'mjust	I'm just
eng	123 |'mjust 456	123 I'm just 456
eng	‘Quse	'Cause
eng	123 ‘Quse 456	123 'Cause 456
eng	€V€I'y	every
eng	123 €V€I'y 456	123 every 456
eng	'7os	'70s
eng	123 '7os 456	123 '70s 456
eng	'8os	'80s
eng	123 '8os 456	123 '80s 456
eng	can*t	can't
eng	123 can*t 456	123 can't 456
eng	can't_	can't_
eng	123 can't_ 456	123 can't_ 456
eng	cHucKl_Es	CHUCKLES
eng	123 cHucKl_Es 456	123 CHUCKLES 456
eng	cl_osEs	CLOSES
eng	123 cl_osEs 456	123 CLOSES 456
eng	COm€	Come
eng	123 COm€ 456	123 Come 456
eng	D¤esn't	Doesn't
eng	123 D¤esn't 456	123 Doesn't 456
eng	d¤n'i	don't
eng	123 d¤n'i 456	123 don't 456
eng	d¤n't	don't
eng	123 d¤n't 456	123 don't 456
eng	d°9	dog
eng	123 d°9 456	123 dog 456
eng	didn'!	didn't
eng	123 didn'! 456	123 didn't 456
eng	Doctor___tell	Doctor... tell
eng	123 Doctor___tell 456	123 Doctor... tell 456
eng	Don,t	Don't
eng	123 Don,t 456	123 Don't 456
eng	don,t	don't
eng	123 don,t 456	123 don't 456
eng	H€Y	Hey
eng	123 H€Y 456	123 Hey 456
eng	H0we·ver	However
eng	123 H0we·ver 456	123 However 456
eng	here,s	here's
eng	123 here,s 456	123 here's 456
eng	Here,s	Here's
eng	123 Here,s 456	123 Here's 456
eng	How,d	How'd
eng	123 How,d 456	123 How'd 456
eng	how,d	how'd
eng	123 how,d 456	123 how'd 456
eng	I,d	I'd
eng	123 I,d 456	123 I'd 456
eng	i,d	I'd
eng	123 i,d 456	123 I'd 456
eng	i,ll	I'll
eng	123 i,ll 456	123 I'll 456
eng	I,ll	I'll
eng	123 I,ll 456	123 I'll 456
eng	i,m	I'm
eng	123 i,m 456	123 I'm 456
eng	I,m	I'm
eng	123 I,m 456	123 I'm 456
eng	i,ve	I've
eng	123 i,ve 456	123 I've 456
eng	I,ve	I've
eng	123 I,ve 456	123 I've 456
eng	ifI'||	if I'll
eng	123 ifI'|| 456	123 if I'll 456
eng	isn,t	isn't
eng	123 isn,t 456	123 isn't 456
eng	Isn,t	Isn't
eng	123 Isn,t 456	123 Isn't 456
eng	it,ll	it'll
eng	123 it,ll 456	123 it'll 456
eng	It,ll	It'll
eng	123 It,ll 456	123 It'll 456
eng	It,s	It's
eng	123 It,s 456	123 It's 456
eng	it,s	it's
eng	123 it,s 456	123 it's 456
eng	IV|oney	Money
eng	123 IV|oney 456	123 Money 456
eng	IV|oney's	Money's
eng	123 IV|oney's 456	123 Money's 456
eng	IVIr.	Mr.
eng	123 IVIr. 456	123 Mr. 456
eng	L,d	I'd
eng	123 L,d 456	123 I'd 456
eng	l,d	I'd
eng	123 l,d 456	123 I'd 456
eng	L,ll	I'll
eng	123 L,ll 456	123 I'll 456
eng	l,ll	I'll
eng	123 l,ll 456	123 I'll 456
eng	l,m	I'm
eng	123 l,m 456	123 I'm 456
eng	L,m	I'm
eng	123 L,m 456	123 I'm 456
eng	L,ve	I've
eng	123 L,ve 456	123 I've 456
eng	l,ve	I've
eng	123 l,ve 456	123 I've 456
eng	l_AuGHING	LAUGHING
eng	123 l_AuGHING 456	123 LAUGHING 456
eng	let,s	let's
eng	123 let,s 456	123 let's 456
eng	Let,s	Let's
eng	123 Let,s 456	123 Let's 456
eng	mOI'€	more
eng	123 mOI'€ 456	123 more 456
eng	move___l	move... I
eng	123 move___l 456	123 move... I 456
eng	mustn,t	mustn't
eng	123 mustn,t 456	123 mustn't 456
eng	Mustn,t	Mustn't
eng	123 Mustn,t 456	123 Mustn't 456
eng	na'l've	naive
eng	123 na'l've 456	123 naive 456
eng	one,s	one's
eng	123 one,s 456	123 one's 456
eng	One,s	One's
eng	123 One,s 456	123 One's 456
eng	She`s	She's
eng	123 She`s 456	123 She's 456
eng	sToPs	STOPS
eng	123 sToPs 456	123 STOPS 456
eng	That,s	That's
eng	123 That,s 456	123 That's 456
eng	that,s	that's
eng	123 that,s 456	123 that's 456
eng	there,s	there's
eng	123 there,s 456	123 there's 456
eng	There,s	There's
eng	123 There,s 456	123 There's 456
eng	They,d	They'd
eng	123 They,d 456	123 They'd 456
eng	they,d	they'd
eng	123 they,d 456	123 they'd 456
eng	They,ll	They'll
eng	123 They,ll 456	123 They'll 456
eng	they,ll	they'll
eng	123 they,ll 456	123 they'll 456
eng	They,re	They're
eng	123 They,re 456	123 They're 456
eng	they,re	they're
eng	123 they,re 456	123 they're 456
eng	they,ve	they've
eng	123 they,ve 456	123 they've 456
eng	They,ve	They've
eng	123 They,ve 456	123 They've 456
eng	'v'Vhere's	Where's
eng	123 'v'Vhere's 456	123 Where's 456
eng	w¤n't	won't
eng	123 w¤n't 456	123 won't 456
eng	we,d	we'd
eng	123 we,d 456	123 we'd 456
eng	We,d	We'd
eng	123 We,d 456	123 We'd 456
eng	we,ll	we'll
eng	123 we,ll 456	123 we'll 456
eng	We,ll	We'll
eng	123 We,ll 456	123 We'll 456
eng	We,re	We're
eng	123 We,re 456	123 We're 456
eng	we,re	we're
eng	123 we,re 456	123 we're 456
eng	we,ve	we've
eng	123 we,ve 456	123 we've 456
eng	We,ve	We've
eng	123 We,ve 456	123 We've 456
eng	Weren,t	Weren't
eng	123 Weren,t 456	123 Weren't 456
eng	weren,t	weren't
eng	123 weren,t 456	123 weren't 456
eng	Wh°ops	Whoops
eng	123 Wh°ops 456	123 Whoops 456
eng	What,s	What's
eng	123 What,s 456	123 What's 456
eng	what,s	what's
eng	123 what,s 456	123 what's 456
eng	Where,s	Where's
eng	123 Where,s 456	123 Where's 456
eng	where,s	where's
eng	123 where,s 456	123 where's 456
eng	Won,t	Won't
eng	123 Won,t 456	123 Won't 456
eng	won,t	won't
eng	123 won,t 456	123 won't 456
eng	wouldn'!	wouldn't
eng	123 wouldn'! 456	123 wouldn't 456
eng	Y¤u'II	You'll
eng	123 Y¤u'II 456	123 You'll 456
eng	Y¤u'll	You'll
eng	123 Y¤u'll 456	123 You'll 456
eng	Y¤u're	You're
eng	123 Y¤u're 456	123 You're 456
eng	y¤u're	you're
eng	123 y¤u're 456	123 you're 456
eng	y¤u've	you've
eng	123 y¤u've 456	123 you've 456
eng	you,d	you'd
eng	123 you,d 456	123 you'd 456
eng	You,d	You'd
eng	123 You,d 456	123 You'd 456
eng	you,ll	you'll
eng	123 you,ll 456	123 you'll 456
eng	You,ll	You'll
eng	123 You,ll 456	123 You'll 456
eng	you,re	you're
eng	123 you,re 456	123 you're 456
eng	You,re	You're
eng	123 You,re 456	123 You're 456
eng	You,ve	You've
eng	123 You,ve 456	123 You've 456
eng	you,ve	you've
eng	123 you,ve 456	123 you've 456
eng	you`re	you're
eng	123 you`re 456	123 you're 456
fin	jä//een	jälleen
fin	123 jä//een 456	123 jälleen 456
fin	K_uka	Kuka
fin	123 K_uka 456	123 Kuka 456
fin	100_vuotiaaksi	100 vuotiaaksi
fin	123 100_vuotiaaksi 456	123 100 vuotiaaksi 456
fin	Viiltäjã_Jackin	Viiltäjä Jackin
fin	123 Viiltäjã_Jackin 456	123 Viiltäjä Jackin 456
fin	Viiltäjä_Jack	Viiltäjä Jack
fin	123 Viiltäjä_Jack 456	123 Viiltäjä Jack 456
fin	Vuokra_auto	Vuokra-auto
fin	123 Vuokra_auto 456	123 Vuokra-auto 456
fin	Kuorma_auto	Kuorma-auto
fin	123 Kuorma_auto 456	123 Kuorma-auto 456
fin	Mesmer_klubille	Mesmer klubille
fin	123 Mesmer_klubille 456	123 Mesmer klubille 456
fin	Mesmer_klubi	Mesmer klubi
fin	123 Mesmer_klubi 456	123 Mesmer klubi 456
fin	Schrenk_Notzing	Schrenk Notzing
fin	123 Schrenk_Notzing 456	123 Schrenk Notzing 456
fin	0/it	Olit
fin	123 0/it 456	123 Olit 456
hrv	bekstvo	bijeg
hrv	123 bekstvo 456	123 bijeg 456
hrv	besom	bijesom
hrv	123 besom 456	123 bijesom 456
hrv	bioskop	kino
hrv	123 bioskop 456	123 kino 456
hrv	ćutanje	šutnja
hrv	123 ćutanje 456	123 šutnja 456
hrv	Ćutanje	Šutnja
hrv	123 Ćutanje 456	123 Šutnja 456
hrv	ćutanjem	šutnjom
hrv	123 ćutanjem 456	123 šutnjom 456
hrv	Ćutanjem	Šutnjom
hrv	123 Ćutanjem 456	123 Šutnjom 456
hrv	detektuje	detektira
hrv	123 detektuje 456	123 detektira 456
hrv	klasifikuju	klasificiraju
hrv	123 klasifikuju 456	123 klasificiraju 456
hrv	konsultujem	konzultiram
hrv	123 konsultujem 456	123 konzultiram 456
hrv	konsultujete	konzultirate
hrv	123 konsultujete 456	123 konzultirate 456
hrv	konsultuju	konzultiraju
hrv	123 konsultuju 456	123 konzultiraju 456
hrv	kvalifikuju	kvalificiraju
hrv	123 kvalifikuju 456	123 kvalificiraju 456
hrv	lepio	lijepio
hrv	123 lepio 456	123 lijepio 456
hrv	Lepio	Lijepio
hrv	123 Lepio 456	123 Lijepio 456
hrv	nasledila	naslijedila
hrv	123 nasledila 456	123 naslijedila 456
hrv	nerzovan	nervozan
hrv	123 nerzovan 456	123 nervozan 456
hrv	nezko	netko
hrv	123 nezko 456	123 netko 456
hrv	nijd	nije
hrv	123 nijd 456	123 nije 456
hrv	obema	objema
hrv	123 obema 456	123 objema 456
hrv	obezbediću	osigurat ću
hrv	123 obezbediću 456	123 osigurat ću 456
hrv	Pocepaj	Poderi
hrv	123 Pocepaj 456	123 Poderi 456
hrv	pocepaj	poderi
hrv	123 pocepaj 456	123 poderi 456
hrv	počmu	počnu
hrv	123 počmu 456	123 počnu 456
hrv	podstrekač	poticatelj
hrv	123 podstrekač 456	123 poticatelj 456
hrv	pomerati	micati
hrv	123 pomerati 456	123 micati 456
hrv	procenat	postotak
hrv	123 procenat 456	123 postotak 456
hrv	procenata	postotaka
hrv	123 procenata 456	123 postotaka 456
hrv	Procenata	Postotaka
hrv	123 Procenata 456	123 Postotaka 456
hrv	sviejt	svijet
hrv	123 sviejt 456	123 svijet 456
hrv	svkai	svaki
hrv	123 svkai 456	123 svaki 456
hrv	ubde	bude
hrv	123 ubde 456	123 bude 456
hrv	ubiit	ubiti
hrv	123 ubiit 456	123 ubiti 456
hrv	Večina	Većina
hrv	123 Večina 456	123 Većina 456
hrv	vrijdan	vrijedan
hrv	123 vrijdan 456	123 vrijedan 456
hrv	zapleni	zaplijeni
hrv	123 zapleni 456	123 zaplijeni 456
hrv	znaći	znači
hrv	123 znaći 456	123 znači 456
hrv	znsti	znati
hrv	123 znsti 456	123 znati 456
hrv	zvezdama	zvijezdama
hrv	123 zvezdama 456	123 zvijezdama 456
hrv	Zvezdama	Zvijezdama
hrv	123 Zvezdama 456	123 Zvijezdama 456
hrv	Bitls	Beatles
hrv	123 Bitls 456	123 Beatles 456
hrv	Bitlsi	Beatlesi
hrv	123 Bitlsi 456	123 Beatlesi 456
hrv	Džejkobu	Jacobu
hrv	123 Džejkobu 456	123 Jacobu 456
hrv	Džobs	Jobs
hrv	123 Džobs 456	123 Jobs 456
hrv	Džobsu	Jobsu
hrv	123 Džobsu 456	123 Jobsu 456
hrv	Džuli	Julie
hrv	123 Džuli 456	123 Julie 456
hrv	Grejs	Grace
hrv	123 Grejs 456	123 Grace 456
hrv	Hemingvej	Hemingway
hrv	123 Hemingvej 456	123 Hemingway 456
hrv	Kejti	Katie
hrv	123 Kejti 456	123 Katie 456
hrv	Mejpls	Maples
hrv	123 Mejpls 456	123 Maples 456
hrv	Januar	Siječanj
hrv	123 Januar 456	123 Siječanj 456
hrv	fiiip	Filip
hrv	123 fiiip 456	123 Filip 456
hrv	hteii	htjeli
hrv	123 hteii 456	123 htjeli 456
hrv	iiegalni	ilegalni
hrv	123 iiegalni 456	123 ilegalni 456
hrv	iijepo	lijepo
hrv	123 iijepo 456	123 lijepo 456
hrv	izmišijotine	izmišljotine
hrv	123 izmišijotine 456	123 izmišljotine 456
hrv	jeii	jeli
hrv	123 jeii 456	123 jeli 456
hrv	koiica	kolica
hrv	123 koiica 456	123 kolica 456
hrv	koiiko	koliko
hrv	123 koiiko 456	123 koliko 456
hrv	lgrallšte	igralište
hrv	123 lgrallšte 456	123 igralište 456
hrv	lmperializam	Imperijalizam
hrv	123 lmperializam 456	123 Imperijalizam 456
hrv	lndije	Indije
hrv	123 lndije 456	123 Indije 456
hrv	lnstltut	Institut
hrv	123 lnstltut 456	123 Institut 456
hrv	lntelu	Intelu
hrv	123 lntelu 456	123 Intelu 456
hrv	lnjuna	Injuna
hrv	123 lnjuna 456	123 Injuna 456
hrv	lnjunima	Injunima
hrv	123 lnjunima 456	123 Injunima 456
hrv	lrsku	Irsku
hrv	123 lrsku 456	123 Irsku 456
hrv	lspricajte	Ispričajte
hrv	123 lspricajte 456	123 Ispričajte 456
hrv	lstrazujete	Istražujete
hrv	123 lstrazujete 456	123 Istražujete 456
hrv	lsuse	Isuse
hrv	123 lsuse 456	123 Isuse 456
hrv	lvan	Ivan
hrv	123 lvan 456	123 Ivan 456
hrv	lvy	Ivy
hrv	123 lvy 456	123 Ivy 456
hrv	lzvidjaci	Izviđači
hrv	123 lzvidjaci 456	123 Izviđači 456
hrv	maii	mali
hrv	123 maii 456	123 mali 456
hrv	metaboiizmu	metabolizmu
hrv	123 metaboiizmu 456	123 metabolizmu 456
hrv	misiiš	misliš
hrv	123 misiiš 456	123 misliš 456
hrv	moiim	molim
hrv	123 moiim 456	123 molim 456
hrv	nedostajaii	nedostajali
hrv	123 nedostajaii 456	123 nedostajali 456
hrv	ostaiim	ostalim
hrv	123 ostaiim 456	123 ostalim 456
hrv	praviia	pravila
hrv	123 praviia 456	123 pravila 456
hrv	predpostavijam	pretpostavljam
hrv	123 predpostavijam 456	123 pretpostavljam 456
hrv	pribiižavanju	približavanju
hrv	123 pribiižavanju 456	123 približavanju 456
hrv	šiic	šlic
hrv	123 šiic 456	123 šlic 456
hrv	voiim	volim
hrv	123 voiim 456	123 volim 456
hrv	žeiim	želim
hrv	123 žeiim 456	123 želim 456
hrv	žeiiš	želiš
hrv	123 žeiiš 456	123 želiš 456
hrv	Grcka	Grčka
hrv	123 Grcka 456	123 Grčka 456
hrv	gresci	grešci
hrv	123 gresci 456	123 grešci 456
hrv	gresku	grešku
hrv	123 gresku 456	123 grešku 456
hrv	mucenje	mučenje
hrv	123 mucenje 456	123 mučenje 456
hrv	nadjes	nađeš
hrv	123 nadjes 456	123 nađeš 456
hrv	Nadjes	Nađeš
hrv	123 Nadjes 456	123 Nađeš 456
hrv	vjencali	vjenčali
hrv	123 vjencali 456	123 vjenčali 456
hrv	vjencati	vjenčati
hrv	123 vjencati 456	123 vjenčati 456
rus	Пр0ИЗ0ШЄЛ	ПРОИЗОШЕЛ
rus	123 Пр0ИЗ0ШЄЛ 456	123 ПРОИЗОШЕЛ 456
rus	Пр0ШЛОМ	ПРОШЛОМ
rus	123 Пр0ШЛОМ 456	123 ПРОШЛОМ 456
swe	'llden	Tiden
swe	123 'llden 456	123 Tiden 456
eng	He has an overactive imagination. We can outthink them.	He has an overactive imagination. We can outthink them.
eng	As is his wont. The public fora are open.	As is his wont. The public fora are open.
eng	Lt Smith is here. Lt was cold.	Lt Smith is here. It was cold.
eng	I wont go. Wont you?	I won't go. Won't you?
eng	The ﬂier has a filet and a whodunit.	The flier has a filet and a whodunit.
eng	x$ergei $ergeix	x$ergei $ergeix
eng	Don'l go. Please don’l.	Don't go. Please don't.
eng	Hello, $ergei. [$COff$]	Hello, Sergei. [scoffs]
eng	The ﬂutist plays.	The flutist plays.
eng	Exacﬂy. It's our joumey.	Exactly. It's our journey.
spa	El cáncer de mama. El niño mama.	El cáncer de mama. El niño mama.
swe	Om tre dar.	Om tre dar.
swe	sﬁäl	stjäl
dan	ﬁeme	fjerne
dan	ﬁnderud	finder ud
deu	Aﬂes	Alles
deu	Pfadﬂndeml	Pfadfindern!
deu	auﬂ/viihlt	aufwühlt
dan	'ﬁanjins	Tianjins
dan	'ﬁlgiv	Tilgiv
dan	'ﬁllad	Tillad
dan	V\ﬂlliam	William
dan	V\ﬂlliams	Williams
dan	erV\ﬂlliam	er William
swe	V\ﬁlliams	Williams
swe	närV\ﬁlliam	när William
swe	V\ﬁlliam	William
swe	'ﬁdigare	Tidigare
fin	poﬂ‹aisi	potkaisi
hrv	CIVIL CIVILIZACIJA IVIama	CIVIL CIVILIZACIJA Mama
hrv	Mi bi smo došli. Vi bi ste došli.	Mi bismo došli. Vi biste došli.
hrv	osjecanja	osjećanja
mkd	се се, не не, и и	сѐ се, не нѐ, и ѝ
eng	They,re here. “Don,t!”	They're here. “Don't!”
eng	I, myself, can't. They, really?	I, myself, can't. They, really?
eng	I can't_	I can't.
deu	Die grof3>artige Straf$e.	Die großartige Straße.
deu	xStraf$e Straf$en	xStraf$e Straf$en
hrv	Ernest Hemingway i Steve Jobs. Maples, Hawaii.	Ernest Hemingway i Steve Jobs. Maples, Hawaii.
hrv	Džuli je tu. lvan je tu.	Julie je tu. Ivan je tu.
hrv	Januar je hladan.	Siječanj je hladan.
hrv	Pokušaj bekstva.	Pokušaj bijega.
hrv	Bekstvo. Bioskop.	Bijeg. Kino.
fin	10/it /0/it 0/item 0/it/path	10/it /0/it 0/item 0/it/path
eng	https://example.org/foo?a/bum	https://example.org/foo?a/bum
eng	C:\data\a/bum.txt	C:\data\a/bum.txt
deu	C:\data\e/ne.txt	C:\data\e/ne.txt
fra	https://example.org/foo?a/bum	https://example.org/foo?a/bum
eng	\\host\share\fr/ends.txt	\\host\share\fr/ends.txt
eng	/tmp/fr/ends	/tmp/fr/ends
eng	//example.org/fr/ends	//example.org/fr/ends
eng	../fr/ends.txt	../fr/ends.txt
eng	a/b and/or AC/DC 1/2	a/b and/or AC/DC 1/2
eng	We/came	We/came
dan	{\A}\A ses.	{\A}Vi ses.
dan	{\Al}<i>\Al du med?</i>	{\Al}<i>Vil du med?</i>
dan	C:\A\Al.txt	C:\A\Al.txt
dan	\A.txt	\A.txt
eng	ii/Ir. Jones, li/lr. Smith	Mr. Jones, Mr. Smith
eng	li/lr	li/lr
eng	V\/hat? I know V\/hat. <i>V\/hat?</i>	What? I know what. <i>What?</i>
eng	See https://example.com for V\/hat follows.	See https://example.com for what follows.
eng	See https://example.com V\/hat follows.	See https://example.com what follows.
eng	You shou/dn go.	You shouldn't go.
eng	You shou/dn't go.	You shouldn't go.
eng	You shou/dn’t go.	You shouldn't go.
eng	You shou/dn '1 go.	You shouldn't go.
eng	shou/dn '1	shouldn't
eng	You shou/dn ’t go.	You shouldn't go.
eng	You shou/dn ‘t go.	You shouldn't go.
eng	shou/dn 't	shouldn't
deu	wei/3	weiß
eng	At Li/0/Academy today.	At Li/0/Academy today.
eng	We hired a campen/an.	We hired a camper van.
deu	/sf/0/1n da? Ja, /sf/0/1n hier?	Ist John da? Ja, ist John hier?
deu	Und \/\/i6fUl'1l€fi Sie sich?	Und wie fühlen Sie sich?
deu	Ja! <i>\/\/il'fUl'1I'€l'1</i> Sie.	Ja! <i>Wir führen</i> Sie.
deu	Es ist ein \/GFQHUQGH.	Es ist ein Vergnügen.
deu	Keine \/OFVVUFf€ für 5€.	Keine Vorwürfe für 5€.
deu	€5 / 10€	€5 / 10€
eng	\Ne're ready.	We're ready.
eng	I think \Ne're ready.	I think we're ready.".Split(new[]{"\r\n","\n"},StringSplitOptions.RemoveEmptyEntries).Select(s=>s.Split('\t'));
 foreach(var g in rows.GroupBy(x=>x[0])){
 using var o=new OcrFixEngine(g.Key,"",parent,true);
 foreach(var row in g){
 var input=row[1];var expected=row[2];sub.Paragraphs[0].Text=input;
 string Fix(string s)=>o.FixOcrErrors(s,sub,0,"","",false,OcrFixEngine.AutoGuessLevel.None);
 var a=Fix(input);n++;
 if(a!=expected || Fix(a)!=a){f++;Console.WriteLine("DIFF "+g.Key+" ["+input+"] => ["+a+"] expected ["+expected+"] twice ["+Fix(a)+"]");}
 }}
 Console.WriteLine("OCR "+n+" failed "+f);Assert.Equal(0,f);
 }
}
