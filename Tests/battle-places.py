"""Start in the default campus battle. Check returning to the same landmark,
using the handbook and deploying again. Only for WestTaihuQA at 1560x720.
"""
from battle import guard, capture, logs, tap, fire, PAUSE, FIRE

EXIT = (1064, 516)
ENTER = (1438, 145)


def visit(current, place):
    tap((1310, 61))
    for _ in range((place//9-current//9) % 3):
        tap((891, 586))
    tap((449+(place % 3)*210, 245+((place % 9)//3)*119))
    tap((1280, 580), .6)


if __name__ == '__main__':
    guard()
    previous = 0
    for place, name in [(1, 'bridge'), (6, 'gate'), (14, 'dorm'), (0, 'library')]:
        tap(PAUSE)
        tap(EXIT, .5)
        capture('return-'+str(previous))
        visit(previous, place)
        capture('roam-'+name)
        tap(ENTER, .5)
        capture('battle-'+name)
        if place:
            fire(FIRE, 630)
            capture('engaged-'+name)
        previous = place
        logs()
