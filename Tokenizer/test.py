# Greatest common divisor (Euclid)
def gcd(a, b):
    while b != 0:
        t = b
        b = a % b
        a = t
    return a

n = gcd(48, 18)
if n > 1:
    print("gcd is", n)
else:
    print("no common divisor")