# Les décisions du bâtisseur

Validé par Guillaume le 22 décembre 2026, sur maquette : quatre décisions sur le chantier de Djéser, la rampe d'abord, une PR chacune.

**But** : le joueur dirige vraiment le chantier, dans un jeu exigeant et réaliste. À éviter : une bonne réponse évidente, des interruptions continuelles, une punition que rien n'annonçait.

## Règles communes

- Devant une décision, le jeu repasse à ×1.
- La rampe attend le joueur. Un incident a un délai, puis le contremaître tranche.
- L'écran donne les faits et l'avis du contremaître. Il ne désigne jamais la bonne option.
- Toute conséquence a une cause que le joueur peut retrouver : registre du scribe, vue en coupe, fatigue affichée.
- Les choix et leurs suites sont sauvegardés. Une ancienne partie reprend avec les réglages du fichier du monument.
- Les réglages vivent dans le JSON du monument.

## 1. La rampe

À chaque projet du roi, avant la première assise qui en a besoin : pente, largeur, face.

| Pente | Blocs par assise | Traîneau lâché, sable mouillé |
|---|---|---|
| 32 % | 2 | dévale |
| 21 % | 3 (aujourd'hui) | dévale |
| 16 % | 4 | s'arrête |

- Plus douce que 16 %, la rampe grossit beaucoup pour deux haleurs de moins, et ne tient plus sur la carte : ce choix n'est pas offert.
- Effectif : `Hauling.TeamSize`. Remblai et danger : `RampDesign`.
- Largeur : 10 m (2 blocs, moitié moins de remblai) ou 20 m. À 10 m les attelages se croisent encore, mais une rampe haute et étroite peut s'ébouler : le haut est à remonter, des remblayeurs sont blessés.
- Sur sable sec, aucun traîneau ne dévale à ces pentes. Mouiller le sable épargne des bras et rend la rampe dangereuse.
- Une rupture de corde sur une pente où le traîneau dévale blesse des haleurs. Des poteaux de retenue, comme à Hatnoub, réduisent ce risque et coûtent du bois et du temps.
- Le sort de chaque corde et de chaque assise est fixé par la graine de la partie : recharger n'y change rien.
- Aujourd'hui seule la face ouest existe : la face vient dans un second temps, après pente et largeur.
- Prévisualisation sur le terrain avant validation (touche R).

Chantiers complets de Djéser, même projet aux trois agrandissements, une seule partie chacun (graine 1234) :

| Projet | Durée | Cordes rompues | Blessés par les cordes | Éboulements |
|---|---|---|---|---|
| 32 %, 10 m, poteaux | 177 h | 3 | 6 | 3 |
| 21 %, 10 m | 177 h | 9 | 16 | 3 |
| 21 %, 20 m | 199 h | 9 | 16 | 0 |
| 16 %, 20 m | 208 h | 0 | 0 | 0 |

## 2. Les équipes

Cinq équipes ; zéro, une ou deux au repos par décade. Le choix se change à tout moment dans l'onglet Ouvriers, sans interrompre le jeu ; le contremaître avertit quand des hommes sont à bout.

- La fatigue suit le calendrier. Jusqu'à 0,2, l'équipe ne ralentit pas : un sprint de deux ou trois décades est gratuit s'il est suivi d'un repos.
- Au-delà, l'allure baisse. Passé 0,3, des hommes se blessent. La fatigue plafonne à 0,5.
- Une équipe fatiguée casse plus de cordes : le danger est multiplié par 1 + 4 × fatigue (`corde_et_fatigue`, 0 pour supprimer l'effet).
- Une équipe au repos finit sa tâche et n'en prend pas d'autre. Un traîneau et ses haleurs sont de la même équipe. Boulangers et réserve ne tournent pas.
- Les blessés guéris reprennent leur métier.
- Les nombres sont des réglages de jeu (`equipes` dans le JSON), pas des mesures historiques.
- Une partie commencée avant cette règle continue sans fatigue : il faut recommencer le chantier.

Chantiers complets de Djéser, rampe à 21 % et 20 m, une seule partie par ligne (graine 1234) :

| Au repos | Durée | Cordes rompues | Blessés | Équipes épuisées |
|---|---|---|---|---|
| aucune | 292 h | 36 | 159 | 58 |
| une | 216 h | 16 | 33 | 0 |
| deux | 238 h | 13 | 26 | 0 |

Les durées du tableau des rampes, plus haut, ont été mesurées sans la fatigue.

Sur le troisième projet seul, alterner sprints et repos (130 h, 15 blessés) vaut presque l'allure d'une équipe au repos (129 h, 24 blessés). Avec une autre graine, l'écart de blessés disparaît presque (41 contre 42).

## 3. La malfaçon

Le scribe contrôle chaque assise achevée qui portera encore au moins trois assises dans le projet en cours. La chance d'un défaut est de 10 %, plus 60 % de la fatigue moyenne : environ quatre ou cinq par chantier avec une équipe au repos.

- Devant un défaut, le jeu repasse à ×1 et aucune pierre ne monte. Sans ordre au bout d'une heure de chantier, le contremaître cale.
- L'écran donne la gravité (léger, net, grave), les assises encore à poser au-dessus et le temps de chaque travail. Il ne dit pas ce que le défaut supportera.
- **Démonter et refaire** : 15 % de l'assise, environ 3 h. Les maçons descellent de vrais blocs et les reposent. Le défaut disparaît.
- **Caler** : 8 % de l'assise, environ 30 min. Le défaut porte plus d'assises avant de s'ouvrir.
- **Continuer** : aucun retard. Le défaut s'ouvre après environ 12, 7 ou 4 assises selon sa gravité, à un tiers près.
- Un défaut qui s'ouvre fend le parement pour toujours, blesse des maçons et fait pencher l'assise du sommet : une grande part est à redresser. Près du sommet, un défaut léger peut ne jamais s'ouvrir.
- Le sort de chaque assise est fixé par la graine : recharger n'y change rien.
- Les nombres sont des réglages de jeu (`malfacons` dans le JSON).

Chantiers complets de Djéser, une équipe au repos, graine 1234, quatre défauts dans chaque partie :

| Ordre donné chaque fois | Durée | Défauts ouverts | Maçons blessés |
|---|---|---|---|
| démonter et refaire | 224 h | 0 | 0 |
| caler | 222 h | 3 | 2 |
| continuer | 229 h | 4 | 8 |

Sans aucune malfaçon, ce chantier dure 216 h. Une seule partie par ligne : les écarts de quelques heures ne sont pas à prendre au pied de la lettre.

## 4. La crue

Le calcaire fin de Tourah n'arrive presque que pendant les quatre mois d'Akhet. Le joueur choisit le nombre de bateaux, de 1 à 8.

- Chaque bateau prend quarante haleurs pour toute la crue et rapporte 26 blocs du jeu par une crue ordinaire, plus ou moins selon la hauteur du Nil (de 0,76 à 1,12).
- La pierre s'entasse au quai et doit durer jusqu'à la crue suivante. Aux basses eaux, un bateau léger apporte trois blocs par mois.
- Trop peu de bateaux : le parement s'arrête. Trop : la pierre dort au quai et les haleurs manquent sur la piste.
- L'écran s'ouvre à la première crue de chaque projet, et le jeu repasse à ×1. Ensuite l'ordre se répète et se change quand on veut (touche N, ou onglet Logistique). Un écran à chaque crue aurait fait dix-huit interruptions.
- Le joueur a dix jours pour décider ; ensuite la flotte part avec l'ordre en cours.
- Les nombres sont des réglages de jeu (`crue` dans le JSON), sauf l'équipage, repris du journal de Merer.
- Les haleurs qui restent se regroupent en attelages complets.

Chantiers complets de Djéser, même ordre chaque année, une équipe au repos, graine 1234 :

| Bateaux | Durée | Temps passé sans pierre de Tourah |
|---|---|---|
| 2 | 292 h | 43 % |
| 4 (réglage de départ) | 233 h | 1 % |
| 6 | 249 h | 0 % |
| 8 | 271 h | 0 % |

Une seule partie par ligne. Ces durées comprennent la fatigue, quatre malfaçons traitées selon leur gravité, et les croisements au sol, qui ajoutent une dizaine d'heures aux tableaux précédents. Avec la graine 77, quatre bateaux donnent 231 h.

## Ce qui est attesté

- Rampe de Hatnoub, temps de Khéops : 20 % ou plus, escaliers et trous de poteaux ([Live Science](https://www.livescience.com/63978-great-pyramid-ramp-discovered.html)). Le tracé des rampes de Djéser est inconnu.
- Journal de Merer, temps de Khéops, juillet à novembre : une quarantaine de bateliers, deux ou trois voyages en dix jours, environ 200 blocs par mois ([Wikipédia](https://en.wikipedia.org/wiki/Diary_of_Merer)).
- Équipes divisées en cinq groupes, fractures soignées ([PBS](https://www.pbs.org/wgbh/nova/article/who-built-the-pyramids/)). Le tour de repos est supposé.
- Meïdoum : parement extérieur fondé sur du sable, effondrement de date discutée ([Wikipédia](https://en.wikipedia.org/wiki/Meidum)). L'incident de Djéser est inventé.

## Approches écartées

- Des cartes d'événements tirées au hasard : simples, mais sans lien avec ce que le joueur a fait.
- Une gestion continue de tous les réglages : riche, mais incompatible avec un chantier que l'on accélère.
