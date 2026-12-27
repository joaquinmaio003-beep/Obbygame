# ACORDATE: DECLARAR EN STEAM

Antes de publicar (o de subir una demo), completar en Steamworks la parte de
**contenido hecho con IA** del formulario de contenido. Lo que se declara aparece en la pagina del juego.

## Texto para pegar

> Algunas animaciones, los enemigos del agua, los carteles del tren y parte de los efectos de sonido se hicieron con
> ayuda de IA. Las animaciones y esos enemigos parten de dibujos originales del autor. La musica, los demas personajes y el
> resto del arte son originales y se hicieron sin IA.

En ingles:

> Some animations, the underwater enemies, the train signs and part of the sound effects were made with the help of
> AI. The animations and those enemies are based on the author's original drawings. The music, the other characters and the rest of
> the art are original and were made without AI.

## Nota del desarrollador (va abajo del texto)

> Una nota del desarrollador: no se dibujar muy bien ni se hacer musica. Este juego lo hago por mi
> cuenta, aprendiendo en el camino, y por eso use IA como ayuda en algunos dibujos y sonidos. Para la musica quise otra cosa:
> me costo mucha plata poder encontrar a un musico que hiciera los temas del juego, y estan hechos por esa persona,
> sin IA. Gracias por jugarlo.

En ingles:

> A note from the developer: I cannot draw very well and I do not know how to make music. I am making this game
> on my own, learning along the way, and that is why I used AI as a help for some of the drawings and
> sounds. For the music I wanted something else: it took a lot of money to find a musician who could make
> the songs for the game, and they were made by them, without AI. Thank you for playing.

## Que hay que declarar

- [ ] **Animaciones de Obby quieto** (`Assets/Resources/Dibujos`): idle_piedrita, idle_farol, idle_sentado
- [ ] **Animaciones de enemigos** (`Assets/Art/Enemy`):
  - Minero: siesta, farol, transpira, tnt_malabares, susto
  - Soldado: recarga, busca, lustra
  - Caballero: miedo, descansa, escudo
- [ ] **Enemigos del agua** (`Assets/Art/Enemy/Agua`): los dibujos originales son del autor, las animaciones y el traje a vapor se hicieron con IA
  - Soldado del agua: quieto, nada, ataca, patrulla, busca, burbuja, siesta
  - Camaron boxeador: quieto, nada, ataca
  - Camaron pistolero: quieto, nada, ataca, y su bala
- [ ] **Carteles del tren** (`Assets/Art/Tren/cartel_*.png`): los 12
- [ ] **Efectos de sonido nuevos** (`Assets/Resources/refe_claud`): los que no se hayan reemplazado

## Que NO hay que declarar (hecho sin IA)

- La musica (`Assets/Audio/Music`): la hizo un musico contratado. Todavia no esta puesta en los niveles.
  - Nombre del musico para los creditos:
- Los efectos de sonido viejos (`Assets/Audio`).
- Los demas personajes, los niveles y el resto de los dibujos.

Si algo de esta lista se rehace de cero o se saca, borrarlo de aca y del texto.

## Antes de publicar

- [ ] Releer las reglas de Steam sobre IA: pueden cambiar.
- [ ] Tener por escrito que el musico deja usar los temas en un juego que se vende, y ponerlo en los creditos.
- [ ] Sacar los trucos de la J (`TrucoTren.cs` y el del jefe).
